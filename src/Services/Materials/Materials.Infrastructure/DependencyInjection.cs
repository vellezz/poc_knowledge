using Materials.Application;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup;
using Materials.Infrastructure.Time;
using Materials.Application.Library.Ports;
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
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Materials.Infrastructure.Features.Contents;
using Materials.Infrastructure.Features.Courses;
using Materials.Infrastructure.Features.Library;
using Materials.Infrastructure.Features.Reading;
using Materials.Infrastructure.Features.Versions;
using Materials.Infrastructure.Features.Workflow;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Messaging.Library;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Write;
using Materials.Infrastructure.Persistence.Write.Configurations;
using Materials.Infrastructure.Persistence.Write.Repositories;
using Materials.Infrastructure.Search;
using Materials.Infrastructure.Search.Indexing;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Infrastructure;

/// <summary>Składanie warstwy infrastruktury dla hosta: model zapisu i odczytu, repozytoria, zapytania, outbox, transport i wyszukiwanie.</summary>
public static class DependencyInjection
{
    /// <summary>Konsumenci magistrali (rejestruje je <c>AddMessaging</c>, gdy transport to <c>rabbitmq</c>).</summary>
    private static readonly MessagingConsumer[] MessagingConsumers = [new(typeof(QuizCompletedConsumer), QuizCompletedConsumer.QueueName)];

    /// <summary>
    /// Rejestruje infrastrukturę serwisu. Oba konteksty EF biorą połączenie <c>ConnectionStrings:Materials</c>; transport
    /// zdarzeń wybiera <c>Events:Transport</c> (<c>none</c>|<c>rabbitmq</c>).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IClock, SystemClock>();

        services.AddDbContext<MaterialsWriteDbContext>((sp, options) => MaterialsWriteDbContext.Configure(options, ConnectionString(sp)));
        services.AddDbContext<MaterialsReadDbContext>((sp, options) => MaterialsReadDbContext.Configure(options, ConnectionString(sp)));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<MaterialsWriteDbContext>());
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

        // Serwisy zapytań wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu).
        services.AddScoped<ContentQueries>();
        services.AddScoped<ContentVersionQueries>();
        services.AddScoped<WorkflowQueries>();
        services.AddScoped<CourseQueries>();
        services.AddScoped<CourseVersionQueries>();
        services.AddScoped<ReaderDictionary>();
        services.AddScoped<ContentReadService>();
        services.AddScoped<CourseReadService>();
        services.AddScoped<SyncService>();
        services.AddScoped<ReferenceQueryService>();
        services.AddScoped<SearchSourceService>();
        services.AddScoped<ActivityReader>();
        services.AddScoped<ICatalogFacts, CatalogFactsQueries>();

        // Potok przypadków użycia, tłumacze zdarzeń na kontrakty i serwisy przypadków użycia (typy wewnętrzne warstwy aplikacji).
        services.AddApplicationPipeline();
        services.AddCatalogApplication();
        services.AddLibraryApplication();

        services.AddEfOutboxSource<MaterialsWriteDbContext>(MaterialsWriteDbContext.Schema);
        services.AddOutbox(configuration);
        services.AddMessaging(configuration, MessagingConsumers);
        services.AddSearch(configuration);
        return services;
    }

    private static string ConnectionString(IServiceProvider sp)
        => sp.GetRequiredService<IConfiguration>().GetConnectionString("Materials")
           ?? throw new InvalidOperationException("Brak ConnectionStrings:Materials.");
}
