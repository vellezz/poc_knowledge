using FluentValidation;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.IntegrationEvents;
using Materials.Application.Library.Courses;
using Materials.Application.Library.Features.Completion;
using Materials.Application.Library.Features.Ingest;
using Materials.Application.Library.Features.Ingest.Appliers;
using Materials.Application.Library.IntegrationEvents;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Application;

/// <summary>
/// Rejestracje typów warstwy aplikacji, które nie są handlerami MediatR (te rejestruje host skanem zestawu): zachowanie
/// potoku, tłumacze zdarzeń na kontrakty i serwisy przypadków użycia. Typy są wewnętrzne, więc rejestruje je ich własny zestaw.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Potok przypadków użycia w kolejności wzorca: Logging → Authorization (<c>[RequiresScope]</c>) → Validation
    /// (walidatory FluentValidation żądań tego zestawu) → Transaction (tylko komendy). Kolejność rejestracji jest kolejnością
    /// wykonania zachowań MediatR. Walidatory pozycji list nie trafiają do kontenera: składa je walidator żądania.
    /// </summary>
    public static IServiceCollection AddApplicationPipeline(this IServiceCollection services)
    {
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        services.AddValidatorsFromAssembly(
            typeof(MaterialsApplication).Assembly,
            filter: validator => typeof(IBaseRequest).IsAssignableFrom(validator.InterfaceType.GetGenericArguments()[0]),
            includeInternalTypes: true);
        services.AddScoped<ProcessingIdentity>();
        return services;
    }

    /// <summary>Katalog: tłumacze zdarzeń domenowych katalogu na kontrakty.</summary>
    public static IServiceCollection AddCatalogApplication(this IServiceCollection services)
    {

        services.AddSingleton<IIntegrationEventTranslator, ContentVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, ContentVersionWithdrawnTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionWithdrawnTranslator>();
        return services;
    }

    /// <summary>Aktywność: tłumacze zdarzeń na kontrakty i serwisy przypadków użycia wołane z handlerów MediatR.</summary>
    public static IServiceCollection AddLibraryApplication(this IServiceCollection services)
    {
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
        return services;
    }
}
