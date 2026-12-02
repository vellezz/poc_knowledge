using Materials.Infrastructure.Persistence.Conversion;
using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Read;

public sealed class MaterialsReadDbContext(DbContextOptions<MaterialsReadDbContext> options) : DbContext(options)
{
    internal IQueryable<ContentRow> Contents => Set<ContentRow>();
    internal IQueryable<ContentVersionRow> ContentVersions => Set<ContentVersionRow>();
    internal IQueryable<ContentVersionExperienceRow> ContentVersionExperiences => Set<ContentVersionExperienceRow>();
    internal IQueryable<ContentVersionTagRow> ContentVersionTags => Set<ContentVersionTagRow>();
    internal IQueryable<ContentVersionPersonRow> ContentVersionPeople => Set<ContentVersionPersonRow>();
    internal IQueryable<ContentVersionSourceRow> ContentVersionSources => Set<ContentVersionSourceRow>();
    internal IQueryable<ContentVersionFollowUpRow> ContentVersionFollowUps => Set<ContentVersionFollowUpRow>();
    internal IQueryable<ContentVersionReferenceRow> ContentVersionReferences => Set<ContentVersionReferenceRow>();
    internal IQueryable<ContentVersionMediaRow> ContentVersionMedia => Set<ContentVersionMediaRow>();
    internal IQueryable<CourseRow> Courses => Set<CourseRow>();
    internal IQueryable<CourseVersionRow> CourseVersions => Set<CourseVersionRow>();
    internal IQueryable<CourseVersionExperienceRow> CourseVersionExperiences => Set<CourseVersionExperienceRow>();
    internal IQueryable<CourseVersionTagRow> CourseVersionTags => Set<CourseVersionTagRow>();
    internal IQueryable<CourseModuleRow> CourseModules => Set<CourseModuleRow>();
    internal IQueryable<LessonRow> Lessons => Set<LessonRow>();
    internal IQueryable<TagRow> Tags => Set<TagRow>();
    internal IQueryable<TermRow> Terms => Set<TermRow>();
    internal IQueryable<PersonRow> People => Set<PersonRow>();
    internal IQueryable<ExperienceRow> Experiences => Set<ExperienceRow>();
    internal IQueryable<LanguageRow> Languages => Set<LanguageRow>();
    internal IQueryable<WorkflowLogRow> WorkflowLogs => Set<WorkflowLogRow>();
    internal IQueryable<FavoriteRow> Favorites => Set<FavoriteRow>();
    internal IQueryable<UserContentStateRow> UserContentStates => Set<UserContentStateRow>();
    internal IQueryable<UserContentPositionRow> UserContentPositions => Set<UserContentPositionRow>();
    internal IQueryable<EnrollmentRow> Enrollments => Set<EnrollmentRow>();
    internal IQueryable<BlockStateRow> BlockStates => Set<BlockStateRow>();
    internal IQueryable<ContentRatingRow> ContentRatings => Set<ContentRatingRow>();
    internal IQueryable<ProcessedClientEventRow> ProcessedClientEvents => Set<ProcessedClientEventRow>();
    internal IQueryable<UserQuizCompletionRow> UserQuizCompletions => Set<UserQuizCompletionRow>();

    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString)
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);

    public override int SaveChanges() => throw ReadOnly();

    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw ReadOnly();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => throw ReadOnly();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        => throw ReadOnly();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");
        DictionaryCodeConventions.Apply(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Write.MaterialsWriteDbContext.Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsReadDbContext).Assembly,
            type => type.Namespace == typeof(MaterialsReadDbContext).Namespace + ".Configurations");
    }

    private static InvalidOperationException ReadOnly()
        => new("Model odczytu jest tylko do odczytu; zapis idzie przez MaterialsWriteDbContext.");
}
