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
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Domain.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Model zapisu serwisu: agregaty (materiały, kursy, ich wersje, słowniki, biblioteka użytkownika), dziennik obiegu oraz tabele
/// outboxa i inboxa MassTransit (<c>OutboxMessage</c>, <c>OutboxState</c>, <c>InboxState</c> — nazwy biblioteki) w schemacie
/// <see cref="Schema"/>. Jedyny właściciel schematu i migracji.
/// <para>
/// Jednostka pracy (<see cref="IUnitOfWork"/>) zapisuje zmiany agregatów, a potem przekazuje ich zdarzenia domenowe handlerom
/// (<see cref="IDomainEventDispatcher"/>, w kolejności podniesienia) i zapisuje to, co dodały: kontrakty w outboxie, wiersze
/// dziennika obiegu i zmiany agregatów, które reagują na zdarzenie (ukończenie materiału po postępie albo quizie, ukończenie
/// kursu po materiale). Zdarzenia podniesione przez handlery idą tą samą drogą, aż żadne nie zostanie — wszystko w jednej
/// transakcji. Zapis przed handlerami jest celowy: handler, który czyta inne agregaty (odczyt blokujący), robi to po zapisie
/// zmiany, która go wywołała, więc dwie równoległe transakcje nie mogą się nawzajem przeoczyć — jedna czeka na drugą albo baza
/// wybiera ofiarę zakleszczenia, którą potok wykonuje ponownie.
/// </para>
/// </summary>
public sealed class MaterialsWriteDbContext(DbContextOptions<MaterialsWriteDbContext> options, IDomainEventDispatcher dispatcher)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "materials";

    /// <summary>
    /// Najwięcej rund „zapis → handlery zdarzeń” jednej jednostki pracy. Łańcuch reakcji biblioteki ma ich cztery (postęp →
    /// ukończenie materiału → ukończenie kursu → kontrakt); więcej oznacza zdarzenia, które wywołują się w kółko.
    /// </summary>
    public const int MaxDispatchRounds = 8;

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
    /// Własna transakcja (READ COMMITTED), a w transakcji, którą otworzył już ktoś inny — konsument z inboxem MassTransit —
    /// udział w niej: zatwierdza ją jej właściciel razem ze stanem inboxa i wiadomościami outboxa konsumenta.
    /// </summary>
    async Task<IUnitOfWorkTransaction> IUnitOfWork.BeginTransactionAsync(CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null)
            return new JoinedTransaction(this);

        _bookkeepingAtBegin = Bookkeeping().ToDictionary(e => e.Entity, e => e.State);
        return new Transaction(this, await Database.BeginTransactionAsync(ct));
    }

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        for (var round = 1; ; round++)
        {
            await SaveChangesAsync(ct);
            var raised = TakeDomainEvents();
            if (raised.Count == 0)
                return;
            if (round == MaxDispatchRounds)
                throw new InvalidOperationException(
                    $"Handlery zdarzeń domenowych wciąż podnoszą nowe zdarzenia po {MaxDispatchRounds} rundach (ostatnie: {raised[0].GetType().Name}).");

            foreach (var domainEvent in raised)
            {
                await dispatcher.DispatchAsync(domainEvent, ct);
            }
        }
    }

    /// <summary>
    /// Porzuca śledzone zmiany i agregaty. Wiersze stanu MassTransit zostają śledzone: stan inboxa konsumenta zapisuje
    /// i zatwierdza potok konsumenta po zakończeniu komendy, a stan outboxa zakresu MassTransit zakłada raz i używa go dla każdej
    /// następnej wiadomości (także w ponownym wykonaniu komendy). Wiersz zapisany w transakcji, która nie została zatwierdzona
    /// (jedna z rund zapisu, potem przegrana współbieżność), wraca do stanu z początku tej transakcji — albo do dodanych, jeśli
    /// powstał w jej trakcie — bo wycofanie usunęło go z bazy.
    /// </summary>
    void IUnitOfWork.DiscardChanges()
    {
        var bookkeeping = Bookkeeping().Select(e => (e.Entity, State: StateAfterRollback(e))).ToList();
        ChangeTracker.Clear();
        foreach (var (entity, state) in bookkeeping)
        {
            Entry(entity).State = state;
        }
    }

    /// <summary>Stany wierszy MassTransit na początku własnej, jeszcze niezatwierdzonej transakcji (<c>null</c> poza nią).</summary>
    private Dictionary<object, EntityState>? _bookkeepingAtBegin;

    private IEnumerable<EntityEntry> Bookkeeping() => ChangeTracker.Entries().Where(e => e.Entity is InboxState or OutboxState);

    private EntityState StateAfterRollback(EntityEntry entry)
        => _bookkeepingAtBegin is null ? entry.State
            : _bookkeepingAtBegin.TryGetValue(entry.Entity, out var atBegin) ? atBegin
            : EntityState.Added;

    /// <summary>Zdarzenia śledzonych agregatów w kolejności ich podniesienia w każdym agregacie; agregaty zapominają je.</summary>
    private List<IDomainEvent> TakeDomainEvents()
    {
        var sources = ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity).Where(s => s.DomainEvents.Count > 0).ToList();
        var raised = sources.SelectMany(s => s.DomainEvents).ToList();
        sources.ForEach(s => s.ClearDomainEvents());
        return raised;
    }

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

    private sealed class Transaction(MaterialsWriteDbContext context, IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public async Task CommitAsync(CancellationToken ct)
        {
            await transaction.CommitAsync(ct);
            context._bookkeepingAtBegin = null;
        }

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    /// <summary>
    /// Udział w cudzej transakcji: zatwierdzenie i wycofanie należą do jej właściciela (potok konsumenta). Krok porzucony bez
    /// zatwierdzenia (wyjątek) przegrywa całą wiadomość: właściciel wycofa transakcję, także swój wpis inboxa, i ponowi ją na tym
    /// samym kontekście — dlatego kontekst zapomina wszystko, co śledził, zamiast zostawić encje wycofanego zapisu.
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
                context.ChangeTracker.Clear();
            }

            return ValueTask.CompletedTask;
        }
    }
}
