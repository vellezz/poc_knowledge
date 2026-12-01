using Materials.Activity.Application.Common;
using Materials.Activity.Application.Courses;
using Materials.Activity.Application.Features.Completion;
using Materials.Activity.Application.Features.Ingest;
using Materials.Activity.Application.Features.Ingest.Appliers;
using Materials.Activity.Application.IntegrationEvents;
using Materials.Activity.Application.Reading;
using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Enrollments;
using Materials.Activity.Domain.Favorites;
using Materials.Activity.Domain.Progress;
using Materials.Activity.Domain.Quizzes;
using Materials.Activity.Domain.Ratings;
using Materials.Activity.Infrastructure.Messaging;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Activity.Infrastructure.Persistence.Repositories;
using Materials.Activity.Infrastructure.Queries;
using Materials.Shared.Application;
using Materials.Shared.Messaging;
using Materials.Shared.Outbox;
using Materials.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Activity.Infrastructure;

public static class ActivityModule
{
    /// <summary>Konsumenci magistrali Aktywności (rejestruje je host przez <c>AddMessaging</c>, gdy transport to <c>rabbitmq</c>).</summary>
    public static IReadOnlyList<MessagingConsumer> MessagingConsumers { get; } =
        [new(typeof(QuizCompletedConsumer), QuizCompletedConsumer.QueueName)];

    /// <summary>
    /// Aktywność: model zapisu (kontekst z połączeniem i interceptorami zarejestrowanego <see cref="ActivityDbContext"/>,
    /// więc wymaga jego wcześniejszej rejestracji), repozytoria, jednostka pracy z tłumaczami zdarzeń, serwisy przypadków
    /// użycia wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu), odczyty i outbox modułu.
    /// Port <see cref="Application.Ports.ICatalogFacts"/> rejestruje host (<c>ContextMap</c>).
    /// </summary>
    public static IServiceCollection AddActivityModule(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddDbContext<ActivityWriteDbContext>((sp, options) =>
            ActivityWriteDbContext.ConfigureFrom(options, sp.GetRequiredService<DbContextOptions<ActivityDbContext>>()));
        services.AddEfOutboxSource<ActivityDbContext>("activity");

        services.AddScoped<IProcessedClientEventRepository, ProcessedClientEventRepository>();
        services.AddScoped<IContentProgressRepository, ContentProgressRepository>();
        services.AddScoped<IEnrollmentRepository, EnrollmentRepository>();
        services.AddScoped<IFavoriteRepository, FavoriteRepository>();
        services.AddScoped<IContentRatingRepository, ContentRatingRepository>();
        services.AddScoped<IChecklistStateRepository, ChecklistStateRepository>();
        services.AddScoped<IQuizCompletionRepository, QuizCompletionRepository>();
        services.AddScoped<IActivityUnitOfWork, ActivityUnitOfWork>();
        // Rozpoznawanie przegranych współbieżności; reguły unikalności Aktywność sprawdza w repozytoriach.
        services.TryAddSingleton<IPersistenceErrors>(new SqlPersistenceErrors([]));

        services.AddSingleton<IIntegrationEventTranslator, ContentOpenedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, ContentCompletedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, FavoriteAddedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, ContentRatedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseEnrolledTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseCompletedTranslator>();

        services.AddScoped<ClientEventProcessor>();
        services.AddScoped<EventChecks>();
        services.AddScoped<IClientEventApplier, ContentOpenedApplier>();
        services.AddScoped<IClientEventApplier, ProgressApplier>();
        services.AddScoped<IClientEventApplier, ChecklistItemApplier>();
        services.AddScoped<IClientEventApplier, RatingApplier>();
        services.AddScoped<IClientEventApplier, FavoriteAddedApplier>();
        services.AddScoped<IClientEventApplier, FavoriteRemovedApplier>();
        services.AddScoped<IClientEventApplier, CourseEnrolledApplier>();
        services.AddScoped<IClientEventApplier, LessonOpenedApplier>();
        services.AddScoped<EnrollmentService>();
        services.AddScoped<ContentCompletion>();
        services.AddScoped<QuizCompletedHandler>();

        services.AddScoped<IActivityReader, ActivityReader>();
        return services;
    }
}
