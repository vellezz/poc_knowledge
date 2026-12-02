using Materials.Application;
using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Common;
using Materials.Application.Library.Reading;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Infrastructure.Features.Library;
using Materials.Infrastructure.Messaging;
using Materials.Infrastructure.Messaging.Library;
using Materials.Infrastructure.Outbox;
using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Persistence.Library;
using Materials.Infrastructure.Persistence.Library.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Materials.Infrastructure;

public static class ActivityModule
{
    /// <summary>Konsumenci magistrali Aktywności (rejestruje je host przez <c>AddMessaging</c>, gdy transport to <c>rabbitmq</c>).</summary>
    public static IReadOnlyList<MessagingConsumer> MessagingConsumers { get; } =
        [new(typeof(QuizCompletedConsumer), QuizCompletedConsumer.QueueName)];

    /// <summary>
    /// Aktywność: model zapisu (kontekst z połączeniem i interceptorami zarejestrowanego <see cref="ActivityDbContext"/>,
    /// więc wymaga jego wcześniejszej rejestracji), repozytoria, jednostka pracy z tłumaczami zdarzeń, serwisy przypadków
    /// użycia wołane z handlerów MediatR (handlery rejestruje host przez skan zestawu), odczyty i outbox modułu.
    /// Port <see cref="Application.Library.Ports.ICatalogFacts"/> rejestruje <see cref="InfrastructureServiceCollectionExtensions"/> (<c>ContextMap</c>).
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

        // Tłumacze zdarzeń i serwisy przypadków użycia Aktywności (typy wewnętrzne warstwy aplikacji).
        services.AddLibraryApplication();

        services.AddScoped<IActivityReader, ActivityReader>();
        return services;
    }
}
