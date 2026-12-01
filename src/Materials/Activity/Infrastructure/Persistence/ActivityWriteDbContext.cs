using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Enrollments;
using Materials.Activity.Domain.Favorites;
using Materials.Activity.Domain.Quizzes;
using Materials.Activity.Domain.Ratings;
using Materials.Activity.Infrastructure.Persistence.Configurations;
using Materials.Shared.Domain;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Materials.Activity.Infrastructure.Persistence;

/// <summary>
/// Model zapisu Aktywności: agregaty domeny zmapowane na te same tabele i kolumny co <see cref="ActivityDbContext"/>, który
/// pozostaje właścicielem schematu i migracji oraz obsługuje stronę odczytu. Wiersze stanu i pozycji materiału są utrzymywane
/// wyłącznie operacjami zbiorowymi repozytorium (reguła w domenie), więc mapuje je te same klasy i konfiguracje co model
/// odczytu; tak samo outbox.
/// </summary>
public sealed class ActivityWriteDbContext(DbContextOptions<ActivityWriteDbContext> options) : DbContext(options)
{
    private readonly List<IHasDomainEvents> _enlisted = [];

    internal DbSet<ProcessedClientEvent> ProcessedClientEvents => Set<ProcessedClientEvent>();
    internal DbSet<Favorite> Favorites => Set<Favorite>();
    internal DbSet<ContentRating> ContentRatings => Set<ContentRating>();
    internal DbSet<ChecklistState> ChecklistStates => Set<ChecklistState>();
    internal DbSet<QuizCompletion> QuizCompletions => Set<QuizCompletion>();
    internal DbSet<Enrollment> Enrollments => Set<Enrollment>();
    internal DbSet<ReadModel.UserContentState> ContentStates => Set<ReadModel.UserContentState>();
    internal DbSet<ReadModel.UserContentPosition> ContentPositions => Set<ReadModel.UserContentPosition>();
    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>
    /// Dostawca jak w <see cref="ActivityDbContext.Configure"/>: błędy poleceń i zapisu logowane na poziomie Debug (naruszenie
    /// indeksu unikalnego jest oczekiwanym wynikiem, a komunikat SQL Servera zawiera wartości klucza — dane osobowe).
    /// </summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => QuietErrors(options.UseSqlServer(connectionString));

    /// <summary>
    /// Konfiguracja z bazy Aktywności (<paramref name="activity"/>, opcje <see cref="ActivityDbContext"/>): przejmuje wprost tylko
    /// połączenie i interceptory, dostawcę ustawia sam. Model, ostrzeżenia ani inne rozszerzenia kontekstu odczytu nie przechodzą.
    /// </summary>
    public static void ConfigureFrom(DbContextOptionsBuilder options, IDbContextOptions activity)
    {
        var relational = RelationalOptionsExtension.Extract(activity);
        if (relational.Connection is { } connection)
        {
            QuietErrors(options.UseSqlServer(connection));
        }
        else
        {
            Configure(options, relational.ConnectionString
                               ?? throw new InvalidOperationException("Konfiguracja bazy Aktywności nie ma połączenia."));
        }

        if (activity.FindExtension<CoreOptionsExtension>()?.Interceptors is { } interceptors)
            options.AddInterceptors(interceptors);
    }

    private static void QuietErrors(DbContextOptionsBuilder options)
        => options.ConfigureWarnings(w => w.Log(
            (RelationalEventId.CommandError, LogLevel.Debug),
            (CoreEventId.SaveChangesFailed, LogLevel.Debug)));

    /// <summary>Agregat użyty przez repozytorium (także bez śledzenia zmian): jego zdarzenia zbierze jednostka pracy.</summary>
    internal T Enlist<T>(T aggregate)
        where T : class, IHasDomainEvents
    {
        if (!_enlisted.Contains(aggregate))
            _enlisted.Add(aggregate);
        return aggregate;
    }

    /// <summary>Porzuca śledzone zmiany i wydane agregaty.</summary>
    internal void DiscardChanges()
    {
        ChangeTracker.Clear();
        _enlisted.Clear();
    }

    /// <summary>Agregaty, których zdarzenia mają trafić do zapisu: użyte przez repozytoria (w kolejności użycia) i śledzone.</summary>
    internal IReadOnlyList<IHasDomainEvents> EventSources()
        => [.. _enlisted.Concat(ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity)).Distinct()];

    /// <summary>Znaczniki czasu jak w <see cref="ActivityDbContext"/>: <c>datetime2</c> z wartością w UTC (D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(ActivityDbContext.Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ActivityWriteDbContext).Assembly,
            type => type.Namespace == typeof(ActivityWriteDbContext).Namespace + ".WriteModel");

        // Mapowania wspólne z modelem odczytu (te same klasy i konfiguracje).
        modelBuilder.ApplyConfiguration(new UserContentStateConfiguration());
        modelBuilder.ApplyConfiguration(new UserContentPositionConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
