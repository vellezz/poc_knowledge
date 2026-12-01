using Materials.Activity.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Materials.Activity.Infrastructure.Persistence;

/// <summary>
/// Schemat <c>activity</c>: dane osobowe użytkownika, usuwane twardo. Materiały i kursy z Katalogu są wskazywane
/// wyłącznie identyfikatorami w kolumnach własnych, bez kluczy obcych poza schemat.
/// </summary>
/// <remarks>
/// Właściciel schematu i migracji oraz model odczytu (<c>ReadModel</c>); zapisy idą przez agregaty
/// <see cref="ActivityWriteDbContext"/>, który dostaje stąd połączenie i interceptory.
/// </remarks>
public class ActivityDbContext(DbContextOptions<ActivityDbContext> options) : DbContext(options)
{
    public const string Schema = "activity";

    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<UserContentState> UserContentStates => Set<UserContentState>();
    public DbSet<UserContentPosition> UserContentPositions => Set<UserContentPosition>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<BlockState> BlockStates => Set<BlockState>();
    public DbSet<ContentRating> ContentRatings => Set<ContentRating>();
    public DbSet<ProcessedClientEvent> ProcessedClientEvents => Set<ProcessedClientEvent>();
    public DbSet<UserQuizCompletion> UserQuizCompletions => Set<UserQuizCompletion>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>
    /// Konfiguruje providera SQL Server: własna tabela historii migracji w schemacie modułu. Błędy poleceń i zapisu EF
    /// logowane są na poziomie Debug: naruszenie indeksu unikalnego jest tu oczekiwanym wynikiem (duplikat, wyścig
    /// wstawień), a komunikat SQL Servera zawiera wartości klucza (identyfikator użytkownika i materiału — dane osobowe).
    /// Błąd, który nie jest obsłużony, i tak trafia do hosta jako wyjątek.
    /// </summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema))
            .ConfigureWarnings(w => w.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug)));

    /// <summary>Znaczniki czasu: <see cref="DateTimeOffset"/> w C#, <c>datetime2</c> z wartością w UTC w bazie (decyzja D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Oba konteksty są w jednym zestawie: tylko konfiguracje tego kontekstu, inaczej model objąłby encje drugiego.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ActivityDbContext).Assembly,
            type => type.Namespace == typeof(ActivityDbContext).Namespace + ".Configurations");
    }
}
