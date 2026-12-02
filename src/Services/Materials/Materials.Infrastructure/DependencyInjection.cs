using MassTransit;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.Common;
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
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Domain.Workflow.Events;
using Materials.Infrastructure.Events;
using Materials.Infrastructure.Features.ContentVersions;
using Materials.Infrastructure.Features.Library;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Markup;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using Materials.Infrastructure.Persistence.Write.Configurations;
using Materials.Infrastructure.Persistence.Write.Repositories;
using Materials.Infrastructure.Search;
using Materials.Infrastructure.Search.Indexing;
using Materials.Infrastructure.Storage;
using Materials.Infrastructure.Time;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, OutboxDelivery outboxDelivery,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        services.AddDbContext<MaterialsWriteDbContext>((sp, options) => MaterialsWriteDbContext.Configure(options, ConnectionString(sp)));
        services.AddDbContext<MaterialsReadDbContext>((sp, options) => MaterialsReadDbContext.Configure(options, ConnectionString(sp)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<MaterialsWriteDbContext>());
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IDomainEventHandler<VersionStateChanged>, WorkflowLogHandler>();
        services.AddSingleton<IPersistenceErrors, SqlPersistenceErrors>();

        services.AddScoped<IContentRepository, ContentRepository>();
        services.AddScoped<IContentVersionRepository, ContentVersionRepository>();
        services.AddScoped<ICourseRepository, CourseRepository>();
        services.AddScoped<ICourseVersionRepository, CourseVersionRepository>();
        services.AddScoped<ITagRepository, TagRepository>();
        services.AddScoped<IPersonRepository, PersonRepository>();
        services.AddScoped<ITermRepository, TermRepository>();
        services.AddScoped<IExperienceRepository, ExperienceRepository>();
        services.AddScoped<ILanguageRepository, LanguageRepository>();
        services.AddScoped<IReferenceDirectory, ReferenceDirectory>();
        services.AddSingleton<IMarkupProcessor, MarkdigMarkupProcessor>();
        services.AddScoped<IProcessedClientEventRepository, ProcessedClientEventRepository>();
        services.AddScoped<IContentProgressRepository, ContentProgressRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IContentRatingRepository, ContentRatingRepository>();
        services.AddScoped<IChecklistStateRepository, ChecklistStateRepository>();
        services.AddScoped<IQuizCompletionRepository, QuizCompletionRepository>();
        services.AddScoped<ILearnerRepository, LearnerRepository>();

        services.AddScoped<ContentVersionReader>();
        services.AddScoped<ReaderDictionary>();
        services.AddScoped<ContentSummaryReader>();
        services.AddScoped<ContentDetailReader>();
        services.AddScoped<CourseSummaryReader>();
        services.AddScoped<ActivityReader>();
        services.AddScoped<MyContentListing>();
        services.AddScoped<MyCourseComposer>();
        services.AddScoped<SearchSourceService>();
        services.AddScoped<ICatalogFacts, CatalogFactsQueries>();

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        services.AddMessaging(configuration, outboxDelivery, configureConsumers);
        services.AddSearch(configuration);
        services.AddStorage(configuration);
        services.AddHealthChecks()
            .AddDbContextCheck<MaterialsWriteDbContext>("sqlserver", tags: [HealthTags.Ready])
            .AddCheck<MigrationsAppliedHealthCheck>(MigrationsAppliedHealthCheck.Name, tags: [HealthTags.Startup]);
        return services;
    }

    private static string ConnectionString(IServiceProvider sp)
        => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
           ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");
}
