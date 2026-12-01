using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Materials.Catalog.Infrastructure.Persistence;

public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string Schema = "catalog";

    public DbSet<Content> Contents => Set<Content>();
    public DbSet<ContentVersion> ContentVersions => Set<ContentVersion>();
    public DbSet<ContentVersionExperience> ContentVersionExperiences => Set<ContentVersionExperience>();
    public DbSet<ContentVersionTag> ContentVersionTags => Set<ContentVersionTag>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<Term> Terms => Set<Term>();
    public DbSet<Person> People => Set<Person>();
    public DbSet<ContentVersionPerson> ContentVersionPeople => Set<ContentVersionPerson>();
    public DbSet<ContentVersionSource> ContentVersionSources => Set<ContentVersionSource>();
    public DbSet<ContentVersionFollowUp> ContentVersionFollowUps => Set<ContentVersionFollowUp>();
    public DbSet<ContentVersionReference> ContentVersionReferences => Set<ContentVersionReference>();
    public DbSet<ContentVersionMedia> ContentVersionMedia => Set<ContentVersionMedia>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseVersion> CourseVersions => Set<CourseVersion>();
    public DbSet<CourseVersionExperience> CourseVersionExperiences => Set<CourseVersionExperience>();
    public DbSet<CourseVersionTag> CourseVersionTags => Set<CourseVersionTag>();
    public DbSet<CourseModule> CourseModules => Set<CourseModule>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<WorkflowLog> WorkflowLogs => Set<WorkflowLog>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<Experience> Experiences => Set<Experience>();
    public DbSet<Language> Languages => Set<Language>();

    /// <summary>Konfiguruje providera SQL Server: własna tabela historii migracji w schemacie modułu.</summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", Schema))
            // Filtr miękkiego usunięcia na Content/Course/Term jest zamierzony: wersje i lekcje usuniętego materiału
            // mają znikać razem z nim, więc ostrzeżenie o wymaganej nawigacji pod filtrem jest tu szumem.
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));

    /// <summary>Znaczniki czasu: <see cref="DateTimeOffset"/> w C#, <c>datetime2</c> z wartością w UTC w bazie (decyzja D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        => builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        // Oba konteksty są w jednym zestawie: tylko konfiguracje tego kontekstu, inaczej model objąłby encje drugiego.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogDbContext).Assembly,
            type => type.Namespace == typeof(CatalogDbContext).Namespace + ".Configurations");
    }
}
