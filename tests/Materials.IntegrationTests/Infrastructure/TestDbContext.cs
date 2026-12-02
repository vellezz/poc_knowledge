using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Materials.IntegrationTests.Infrastructure;

/// <summary>
/// Kontekst tylko dla testów: zasiewanie i sprawdzanie wierszy wprost w bazie. Ma mapowania modelu odczytu
/// (<c>Read.Configurations</c>), ale — w odróżnieniu od <see cref="MaterialsReadDbContext"/>, który zapis odrzuca — śledzi
/// zmiany i zapisuje. Kod serwisu go nie zna.
/// </summary>
internal sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    public DbSet<ContentRow> Contents => Set<ContentRow>();
    public DbSet<ContentVersionRow> ContentVersions => Set<ContentVersionRow>();
    public DbSet<ContentVersionExperienceRow> ContentVersionExperiences => Set<ContentVersionExperienceRow>();
    public DbSet<ContentVersionTagRow> ContentVersionTags => Set<ContentVersionTagRow>();
    public DbSet<ContentVersionPersonRow> ContentVersionPeople => Set<ContentVersionPersonRow>();
    public DbSet<ContentVersionSourceRow> ContentVersionSources => Set<ContentVersionSourceRow>();
    public DbSet<ContentVersionFollowUpRow> ContentVersionFollowUps => Set<ContentVersionFollowUpRow>();
    public DbSet<ContentVersionReferenceRow> ContentVersionReferences => Set<ContentVersionReferenceRow>();
    public DbSet<ContentVersionMediaRow> ContentVersionMedia => Set<ContentVersionMediaRow>();
    public DbSet<CourseRow> Courses => Set<CourseRow>();
    public DbSet<CourseVersionRow> CourseVersions => Set<CourseVersionRow>();
    public DbSet<CourseVersionExperienceRow> CourseVersionExperiences => Set<CourseVersionExperienceRow>();
    public DbSet<CourseVersionTagRow> CourseVersionTags => Set<CourseVersionTagRow>();
    public DbSet<CourseModuleRow> CourseModules => Set<CourseModuleRow>();
    public DbSet<LessonRow> Lessons => Set<LessonRow>();
    public DbSet<TagRow> Tags => Set<TagRow>();
    public DbSet<TermRow> Terms => Set<TermRow>();
    public DbSet<PersonRow> People => Set<PersonRow>();
    public DbSet<ExperienceRow> Experiences => Set<ExperienceRow>();
    public DbSet<LanguageRow> Languages => Set<LanguageRow>();
    public DbSet<WorkflowLogRow> WorkflowLogs => Set<WorkflowLogRow>();
    public DbSet<FavoriteRow> Favorites => Set<FavoriteRow>();
    public DbSet<UserContentStateRow> UserContentStates => Set<UserContentStateRow>();
    public DbSet<UserContentPositionRow> UserContentPositions => Set<UserContentPositionRow>();
    public DbSet<EnrollmentRow> Enrollments => Set<EnrollmentRow>();
    public DbSet<BlockStateRow> BlockStates => Set<BlockStateRow>();
    public DbSet<ContentRatingRow> ContentRatings => Set<ContentRatingRow>();
    public DbSet<ProcessedClientEventRow> ProcessedClientEvents => Set<ProcessedClientEventRow>();
    public DbSet<UserQuizCompletionRow> UserQuizCompletions => Set<UserQuizCompletionRow>();

    public static TestDbContext Create(string connectionString)
        => new(new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlServer(connectionString)
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning))
            .Options);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(MaterialsWriteDbContext.Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsReadDbContext).Assembly,
            type => type.Namespace == typeof(MaterialsReadDbContext).Namespace + ".Configurations");
    }
}
