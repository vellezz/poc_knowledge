using FluentValidation;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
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
/// Składanie warstwy aplikacji dla hostów (Api i Worker wołają <see cref="AddApplication"/> w <c>Program.cs</c>): handlery
/// MediatR tego zestawu, potok, walidatory, tłumacze zdarzeń na kontrakty i serwisy przypadków użycia. Typy są
/// wewnętrzne, więc rejestruje je ich własny zestaw.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Rejestruje warstwę aplikacji. Potok w kolejności wzorca: Logging → Authorization (<c>[RequiresScope]</c>) →
    /// Validation (walidatory FluentValidation żądań tego zestawu) → Transaction (tylko komendy); kolejność rejestracji jest
    /// kolejnością wykonania zachowań MediatR. Walidatory pozycji list nie trafiają do kontenera: składa je walidator żądania.
    /// Handlery zapytań (infrastruktura) rejestruje <c>AddInfrastructure</c>.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MaterialsApplication).Assembly));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        services.AddValidatorsFromAssembly(
            typeof(MaterialsApplication).Assembly,
            filter: validator => typeof(IBaseRequest).IsAssignableFrom(validator.InterfaceType.GetGenericArguments()[0]),
            includeInternalTypes: true);

        // Tłumacze zdarzeń domenowych na kontrakty: katalog.
        services.AddSingleton<IIntegrationEventTranslator, ContentVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, ContentVersionWithdrawnTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionPublishedTranslator>();
        services.AddSingleton<IIntegrationEventTranslator, CourseVersionWithdrawnTranslator>();

        // Biblioteka: tłumacze zdarzeń i serwisy przypadków użycia wołane z handlerów MediatR.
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
