using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Materials.Infrastructure.Persistence.Read;

/// <summary>
/// Model odczytu serwisu: płaskie wiersze (<c>…Row</c>) na tabelach, których właścicielem jest model zapisu
/// (<see cref="Write.MaterialsWriteDbContext"/>). Bez śledzenia zmian i bez migracji; mapuje tylko tabele, kolumny, klucze
/// i nawigacje potrzebne zapytaniom.
/// </summary>
public sealed class MaterialsReadDbContext(DbContextOptions<MaterialsReadDbContext> options) : DbContext(options)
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

    /// <summary>SQL Server, zapytania bez śledzenia zmian.</summary>
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
            // Filtr miękkiego usunięcia na materiale, kursie i pojęciu jest zamierzony: wersje i lekcje usuniętego materiału
            // mają znikać razem z nim, więc ostrzeżenie o wymaganej nawigacji pod filtrem jest tu szumem.
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));

    /// <summary>Znaczniki czasu jak w modelu zapisu: <c>datetime2</c> z wartością w UTC (D20).</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Write.MaterialsWriteDbContext.Schema);
        // Model zapisu jest w tym samym zestawie: tylko konfiguracje modelu odczytu.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsReadDbContext).Assembly,
            type => type.Namespace == typeof(MaterialsReadDbContext).Namespace + ".Configurations");
    }
}
