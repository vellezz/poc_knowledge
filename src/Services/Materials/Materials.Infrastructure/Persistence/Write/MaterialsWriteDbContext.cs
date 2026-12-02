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
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Model zapisu serwisu: agregaty (materiały, kursy, ich wersje, słowniki, biblioteka użytkownika), dziennik obiegu oraz tabele
/// outboxa i inboxa MassTransit (<c>OutboxMessage</c>, <c>OutboxState</c>, <c>InboxState</c> — nazwy biblioteki) w schemacie
/// <see cref="Schema"/>. Jedyny właściciel schematu i migracji.
/// <para>
/// Jednostka pracy (<see cref="IUnitOfWork"/>) jak we wzorcu: zbiera zdarzenia domenowe śledzonych agregatów, przekazuje je
/// handlerom (<see cref="IDomainEventDispatcher"/>, w kolejności podniesienia) — tłumacze publikują kontrakty do outboxa tego
/// kontekstu, dziennik obiegu dopisuje wiersz — i zapisuje wszystko jednym <c>SaveChanges</c> w tej samej transakcji. Handler
/// nie zmienia agregatów: zdarzenie podniesione w trakcie przekazywania kończy zapis wyjątkiem, zamiast po cichu przepaść.
/// </para>
/// </summary>
public sealed class MaterialsWriteDbContext(DbContextOptions<MaterialsWriteDbContext> options, IDomainEventDispatcher dispatcher)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "materials";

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
    internal DbSet<ContentProgress> ContentProgresses => Set<ContentProgress>();
    internal DbSet<Learner> Learners => Set<Learner>();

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

    bool IUnitOfWork.HasActiveTransaction => Database.CurrentTransaction is not null;

    /// <summary>
    /// Własna transakcja (READ COMMITTED) zaczyna się na czystym stanie: kontekst zapomina agregaty śledzone przez poprzednie komendy
    /// zakresu (partia zdarzeń klienta wysyła ich wiele), więc komenda czyta je od nowa. W transakcji, którą otworzył już ktoś inny
    /// — konsument z inboxem MassTransit — udział w niej: zatwierdza ją jej właściciel razem ze stanem inboxa i outboxa konsumenta.
    /// </summary>
    async Task<IUnitOfWorkTransaction> IUnitOfWork.BeginTransactionAsync(CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null)
            return new JoinedTransaction(this);

        ForgetTrackedChanges();
        return new Transaction(await Database.BeginTransactionAsync(ct));
    }

    /// <summary>Zdarzenia domenowe → handlery → jeden zapis. Zdarzenie podniesione przez handler to błąd programu (wyjątek).</summary>
    async Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        foreach (var domainEvent in TakeDomainEvents())
        {
            await dispatcher.DispatchAsync(domainEvent, ct);
        }

        if (TakeDomainEvents() is [var nested, ..])
            throw new InvalidOperationException($"Handler zdarzenia domenowego podniósł nowe zdarzenie ({nested.GetType().Name}); handlery nie zmieniają agregatów.");

        await SaveChangesAsync(ct);
    }

    void IUnitOfWork.DiscardChanges() => ForgetTrackedChanges();

    /// <summary>
    /// Porzuca śledzone zmiany i agregaty. Wiersze stanu MassTransit zostają śledzone w swoim stanie: stan inboxa konsumenta
    /// zapisuje i zatwierdza potok konsumenta po zakończeniu komendy, a stan outboxa zakresu MassTransit zakłada raz i używa go
    /// dla każdej następnej wiadomości (także w ponownym wykonaniu komendy).
    /// </summary>
    private void ForgetTrackedChanges()
    {
        var bookkeeping = ChangeTracker.Entries().Where(e => e.Entity is InboxState or OutboxState).Select(e => (e.Entity, e.State)).ToList();
        ChangeTracker.Clear();
        foreach (var (entity, state) in bookkeeping)
        {
            Entry(entity).State = state;
        }
    }

    /// <summary>Zdarzenia śledzonych agregatów w kolejności ich podniesienia w każdym agregacie; agregaty zapominają je.</summary>
    private List<IDomainEvent> TakeDomainEvents()
    {
        var sources = ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity).Where(s => s.DomainEvents.Count > 0).ToList();
        var raised = sources.SelectMany(s => s.DomainEvents).ToList();
        sources.ForEach(s => s.ClearDomainEvents());
        return raised;
    }

    /// <summary>Znaczniki czasu: <see cref="DateTimeOffset"/> w C#, <c>datetime2</c> z wartością w UTC w bazie (decyzja D20); kody słowników jako obiekty wartości.</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");
        DictionaryCodeConventions.Apply(configurationBuilder);
    }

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

    /// <summary>
    /// Udział w cudzej transakcji: zatwierdzenie i wycofanie należą do jej właściciela (potok konsumenta). Krok porzucony bez
    /// zatwierdzenia (wyjątek) przegrywa całą wiadomość: właściciel wycofa transakcję, także swój wpis inboxa, i ponowi ją na tym
    /// samym kontekście — dlatego kontekst zapomina śledzone zmiany i agregaty wycofanego zapisu, a wiersze stanu inboxa
    /// i outboxa MassTransit zostawia w ich stanie (<see cref="ForgetTrackedChanges"/>), bo zarządza nimi potok konsumenta.
    /// </summary>
    private sealed class JoinedTransaction(MaterialsWriteDbContext context) : IUnitOfWorkTransaction
    {
        private bool _committed;

        public Task CommitAsync(CancellationToken ct)
        {
            _committed = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            if (!_committed)
            {
                context.ForgetTrackedChanges();
            }

            return ValueTask.CompletedTask;
        }
    }
}
