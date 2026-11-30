using Materials.Activity.Entities;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity;

/// <summary>
/// Schemat <c>activity</c>: dane osobowe użytkownika, usuwane twardo. Materiały i kursy z Katalogu są wskazywane
/// wyłącznie identyfikatorami w kolumnach własnych, bez kluczy obcych poza schemat.
/// </summary>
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

    /// <summary>Konfiguruje providera SQL Server: własna tabela historii migracji w schemacie modułu.</summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options.UseSqlServer(connectionString,
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    /// <summary>Znaczniki czasu: <see cref="DateTimeOffset"/> w C#, <c>datetime2</c> z wartością w UTC w bazie (decyzja D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ActivityDbContext).Assembly);
    }
}
