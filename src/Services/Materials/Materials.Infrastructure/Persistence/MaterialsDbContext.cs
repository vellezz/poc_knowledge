using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Materials.Application.BuildingBlocks;
using Materials.Application.IntegrationEvents;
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
using Materials.Domain.Workflow.Events;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Materials.Infrastructure.Persistence;

public sealed class MaterialsDbContext(DbContextOptions<MaterialsDbContext> options, IServiceProvider services)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "materials";

    public const string HealthCheckName = "sqlserver";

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
    internal DbSet<ReadingPosition> ReadingPositions => Set<ReadingPosition>();

    // Transient faults are retried briefly; a request that still fails answers 503 and the caller retries.
    public static void Configure(DbContextOptionsBuilder options, string connectionString)
        => options
            .UseSqlServer(connectionString, sql => sql
                .MigrationsHistoryTable("__EFMigrationsHistory", Schema)
                .EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(1), errorNumbersToAdd: null))
            .ConfigureWarnings(w => w.Log(
                (RelationalEventId.CommandError, LogLevel.Debug),
                (CoreEventId.SaveChangesFailed, LogLevel.Debug)));

    bool IUnitOfWork.HasActiveTransaction => Database.CurrentTransaction is not null;

    Task<TResult> IUnitOfWork.ExecuteWithRetryAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken ct)
        => Database.CreateExecutionStrategy().ExecuteAsync(operation, ct);

    async Task<IUnitOfWorkTransaction> IUnitOfWork.BeginTransactionAsync(CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null)
            return new JoinedTransaction(this);

        ForgetTrackedChanges();
        return new Transaction(await Database.BeginTransactionAsync(ct));
    }

    async Task IUnitOfWork.SaveChangesAsync(CancellationToken ct)
    {
        foreach (var domainEvent in TakeDomainEvents())
        {
            if (domainEvent is VersionStateChanged change) WorkflowLogs.Add(WorkflowLog.Of(change));
            // Resolved per call: MassTransit's scoped publish endpoint itself depends on this context.
            if (IntegrationEventMapper.From(domainEvent) is { } message)
                await services.GetRequiredService<IPublishEndpoint>().Publish(message, ct);
        }

        try
        {
            await SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (exception is DbUpdateConcurrencyException || SqlErrors.IsUniqueViolation(exception))
        {
            throw new ConcurrencyConflictException(exception);
        }
    }

    void IUnitOfWork.DiscardChanges() => ForgetTrackedChanges();

    private void ForgetTrackedChanges()
    {
        var bookkeeping = ChangeTracker.Entries().Where(e => e.Entity is InboxState or OutboxState).Select(e => (e.Entity, e.State)).ToList();
        ChangeTracker.Clear();
        foreach (var (entity, state) in bookkeeping)
        {
            Entry(entity).State = state;
        }
    }

    private List<IDomainEvent> TakeDomainEvents()
    {
        var sources = ChangeTracker.Entries<IHasDomainEvents>().Select(e => e.Entity).Where(s => s.DomainEvents.Count > 0).ToList();
        var raised = sources.SelectMany(s => s.DomainEvents).ToList();
        sources.ForEach(s => s.ClearDomainEvents());
        return raised;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");
        ValueObjectConventions.Apply(configurationBuilder);
        configurationBuilder.IgnoreAny<IReadOnlyList<IDomainEvent>>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MaterialsDbContext).Assembly,
            type => type.Namespace == typeof(MaterialsDbContext).Namespace + ".Configurations");

        // A version is hidden together with its soft-deleted parent; the parent sets carry their own filter.
        modelBuilder.Entity<ContentVersion>().HasQueryFilter(v => Contents.Any(c => c.Id == v.ContentId));
        modelBuilder.Entity<CourseVersion>().HasQueryFilter(v => Courses.Any(c => c.Id == v.CourseId));
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }

    private sealed class Transaction(IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);

        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }

    private sealed class JoinedTransaction(MaterialsDbContext context) : IUnitOfWorkTransaction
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
