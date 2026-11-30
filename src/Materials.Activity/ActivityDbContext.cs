using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity;

public class ActivityDbContext(DbContextOptions<ActivityDbContext> options) : DbContext(options)
{
    public const string Schema = "activity";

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
