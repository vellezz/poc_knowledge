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

/// <summary>
/// Składanie warstwy infrastruktury dla hostów (Api i Worker wołają <see cref="AddInfrastructure"/> w <c>Program.cs</c>, obok
/// <c>AddApplication</c>): model zapisu i odczytu, repozytoria, handlery zapytań, wyszukiwanie, komunikaty i sprawdzenia zdrowia.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Rejestruje infrastrukturę serwisu. Oba konteksty EF biorą połączenie <c>ConnectionStrings:Materials</c>, magistrala —
    /// <c>ConnectionStrings:RabbitMq</c>.
    /// </summary>
    /// <param name="services">Kontener hosta.</param>
    /// <param name="configuration">Konfiguracja hosta.</param>
    /// <param name="outboxDelivery"><see cref="OutboxDelivery.Disabled"/> w Api, <see cref="OutboxDelivery.Enabled"/> w Workerze.</param>
    /// <param name="configureConsumers">Konsumenci magistrali (Worker); <c>null</c> w Api.</param>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, OutboxDelivery outboxDelivery,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        services.AddDbContext<MaterialsWriteDbContext>((sp, options) => MaterialsWriteDbContext.Configure(options, ConnectionString(sp)));
        services.AddDbContext<MaterialsReadDbContext>((sp, options) => MaterialsReadDbContext.Configure(options, ConnectionString(sp)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<MaterialsWriteDbContext>());
        // Zdarzenia domenowe jednostki pracy: tłumacze na kontrakty rejestruje AddApplication, dziennik obiegu — tutaj.
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IDomainEventHandler<VersionStateChanged>, WorkflowLogHandler>();
        // Rozpoznawanie przegranych współbieżności (rowversion, indeks unikalny) dla potoku komend.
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

        // Projekcje wspólne kilku handlerów zapytań (handlery rejestruje skan zestawu poniżej).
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

        // Handlery zapytań (strona odczytu) i przebudowy indeksu leżą w tym zestawie.
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(DependencyInjection).Assembly));

        services.AddMessaging(configuration, outboxDelivery, configureConsumers);
        services.AddSearch(configuration);
        services.AddStorage(configuration);
        // /health/ready: SQL Server, storage when configured (AddStorage) and, in the Worker, the bus (AddMessaging).
        // /health/startup: migrations applied. The /health report adds Meilisearch (AddSearch) and the bus in the Api.
        services.AddHealthChecks()
            .AddDbContextCheck<MaterialsWriteDbContext>("sqlserver", tags: [HealthTags.Ready])
            .AddCheck<MigrationsAppliedHealthCheck>(MigrationsAppliedHealthCheck.Name, tags: [HealthTags.Startup]);
        return services;
    }

    private static string ConnectionString(IServiceProvider sp)
        => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
           ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");
}
