using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Materials.Application.BuildingBlocks;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Domain.Workflow.Events;
using Materials.Infrastructure.Persistence.Write.Records;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Model zapisu serwisu: agregaty (materiały, kursy, ich wersje, słowniki, biblioteka użytkownika), dziennik obiegu, wiersze
/// postępu oraz tabele outboxa i inboxa MassTransit (<c>OutboxMessage</c>, <c>OutboxState</c>, <c>InboxState</c> — nazwy
/// biblioteki) w schemacie <see cref="Schema"/>. Jedyny właściciel schematu i migracji.
/// <para>
/// Jednostka pracy (<see cref="IUnitOfWork"/>): przed zapisem zbiera zdarzenia domenowe agregatów wydanych przez repozytoria
/// i nowych, w kolejności ich podniesienia dopisuje wiersz dziennika obiegu dla każdej zmiany stanu wersji i publikuje
/// (<see cref="IIntegrationEventPublisher"/>) kontrakt każdego zdarzenia z tłumaczem — publikacja trafia do outboxa tego
/// kontekstu, więc zapisuje się w tym samym zapisie (i transakcji) co zmiana stanu.
/// </para>
/// </summary>
/// <param name="services">
/// Zakres DI kontekstu: tłumacze zdarzeń i wydawca zdarzeń integracyjnych są brani dopiero przy zapisie, bo wydawca pisze do
/// outboxa tego właśnie kontekstu (zależy od niego).
/// </param>
public sealed class MaterialsWriteDbContext(DbContextOptions<MaterialsWriteDbContext> options, IServiceProvider services)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "materials";

    private readonly List<IHasDomainEvents> _enlisted = [];

    internal DbSet<Content> Contents => Set<Content>();
    internal DbSet<ContentVersion> ContentVersions => Set<ContentVersion>();
    internal DbSet<Course> Courses => Set<Course>();
    internal DbSet<CourseVersion> CourseVersions => Set<CourseVersion>();
    internal DbSet<Tag> Tags => Set<Tag>();
    internal DbSet<Person> People => Set<Person>();
    internal DbSet<Term> Terms => Set<Term>();
    internal DbSet<Experience> Experiences => Set<Experience>();
    internal DbSet<Language> Languages => Set<Language>();
    internal DbSet<WorkflowLog> WorkflowLogs => Set<WorkflowLog>();
    internal DbSet<ProcessedClientEvent> ProcessedClientEvents => Set<ProcessedClientEvent>();
    internal DbSet<Favorite> Favorites => Set<Favorite>();
    internal DbSet<ContentRating> ContentRatings => Set<ContentRating>();
    internal DbSet<ChecklistState> ChecklistStates => Set<ChecklistState>();
    internal DbSet<QuizCompletion> QuizCompletions => Set<QuizCompletion>();
    internal DbSet<Enrollment> Enrollments => Set<Enrollment>();
    internal DbSet<UserContentState> ContentStates => Set<UserContentState>();
    internal DbSet<UserContentPosition> ContentPositions => Set<UserContentPosition>();

    /// <summary>
    /// SQL Server z tabelą historii migracji w schemacie serwisu. Błędy poleceń i zapisu EF logowane są na poziomie Debug:
    /// naruszenie indeksu unikalnego jest tu oczekiwanym wynikiem (duplikat, wyścig wstawień), a komunikat SQL Servera zawiera
    /// wartości klucza (np. identyfikator użytkownika — dane osobowe). Błąd, który nie jest obsłużony, i tak trafia do hosta jako wyjątek.
    /// </summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema))
            .ConfigureWarnings(w => w.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug)));

    /// <summary>
    /// Własna transakcja (READ COMMITTED), a w transakcji, którą otworzył już ktoś inny — konsument z inboxem MassTransit —
    /// udział w niej: zatwierdza ją jej właściciel razem ze stanem inboxa i wiadomościami outboxa konsumenta.
    /// </summary>
    async Task<IUnitOfWorkTransaction> IUnitOfWork.BeginTransactionAsync(CancellationToken ct)
        => Database.CurrentTransaction is null ? new Transaction(await Database.BeginTransactionAsync(ct)) : JoinedTransaction.Instance;

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        var sources = EventSources();
        var translators = services.GetServices<IIntegrationEventTranslator>().ToDictionary(t => t.EventType);
        foreach (var domainEvent in sources.SelectMany(s => s.DomainEvents))
        {
            if (domainEvent is VersionStateChanged change)
            {
                WorkflowLogs.Add(new WorkflowLog
                {
                    Id = Guid.CreateVersion7(), VersionId = change.VersionId, SubjectKind = change.Subject,
                    FromState = change.From, ToState = change.To, UserId = change.UserId, At = change.OccurredAt, Comment = change.Comment,
                });
            }

            if (translators.TryGetValue(domainEvent.GetType(), out var translator))
            {
                await services.GetRequiredService<IIntegrationEventPublisher>().PublishAsync(translator.Translate(domainEvent), ct);
            }
        }

        await SaveChangesAsync(ct);
        foreach (var source in sources)
        {
            source.ClearDomainEvents();
        }
    }

    /// <summary>
    /// Porzuca śledzone zmiany i wydane agregaty. Wiersze stanu MassTransit zostają śledzone w swoim stanie: stan inboxa
    /// konsumenta zapisuje i zatwierdza potok konsumenta po zakończeniu komendy, a stan outboxa zakresu MassTransit zakłada raz
    /// i używa go dla każdej następnej wiadomości (także w ponownym wykonaniu komendy).
    /// </summary>
    void IUnitOfWork.DiscardChanges()
    {
        var bookkeeping = ChangeTracker.Entries().Where(e => e.Entity is InboxState or OutboxState).Select(e => (e.Entity, e.State)).ToList();
        ChangeTracker.Clear();
        _enlisted.Clear();
        foreach (var (entity, state) in bookkeeping)
        {
            Entry(entity).State = state;
        }
    }

    /// <summary>Agregat wydany przez repozytorium (także bez śledzenia zmian): jego zdarzenia zbierze jednostka pracy.</summary>
    internal T Enlist<T>(T aggregate)
        where T : class, IHasDomainEvents
    {
        if (!_enlisted.Contains(aggregate))
        {
            _enlisted.Add(aggregate);
        }

        return aggregate;
    }

    /// <summary>Agregaty, których zdarzenia mają trafić do zapisu: wydane przez repozytoria (w kolejności wydania) i śledzone (nowe).</summary>
    private List<IHasDomainEvents> EventSources()
        => [.. _enlisted.Concat(ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity)).Distinct()];

    /// <summary>Znaczniki czasu: <see cref="DateTimeOffset"/> w C#, <c>datetime2</c> z wartością w UTC w bazie (decyzja D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Kontekst odczytu jest w tym samym zestawie: tylko konfiguracje modelu zapisu.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsWriteDbContext).Assembly,
            type => type.Namespace == typeof(MaterialsWriteDbContext).Namespace + ".Configurations");
        // Outbox i inbox MassTransit: nazwy tabel i kolumn biblioteki (wyjątek od konwencji nazw bazy).
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }

    private sealed class Transaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    /// <summary>Udział w cudzej transakcji: zatwierdzenie i zwolnienie należą do jej właściciela.</summary>
    private sealed class JoinedTransaction : IUnitOfWorkTransaction
    {
        public static readonly JoinedTransaction Instance = new();

        public Task CommitAsync(CancellationToken ct) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
