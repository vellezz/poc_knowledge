using FluentValidation;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.IntegrationEvents;
using Materials.Application.Library.Completion;
using Materials.Application.Library.IntegrationEvents;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.CourseVersions.Events;
using MediatR;
using Enrollments = Materials.Domain.Library.Enrollments.Events;
using Favorites = Materials.Domain.Library.Favorites.Events;
using Progress = Materials.Domain.Library.Progress.Events;
using Quizzes = Materials.Domain.Library.Quizzes.Events;
using Ratings = Materials.Domain.Library.Ratings.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.Application;

/// <summary>
/// Składanie warstwy aplikacji dla hostów (Api i Worker wołają <see cref="AddApplication"/> w <c>Program.cs</c>): handlery
/// MediatR tego zestawu, potok, walidatory i handlery zdarzeń domenowych (tłumacze na kontrakty i reakcje biblioteki). Typy są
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

        // Tłumacze zdarzeń domenowych na kontrakty (handlery zdarzeń domenowych publikujące do outboxa): katalog.
        services.AddScoped<IDomainEventHandler<ContentVersionPublished>, ContentVersionPublishedTranslator>();
        services.AddScoped<IDomainEventHandler<ContentVersionWithdrawn>, ContentVersionWithdrawnTranslator>();
        services.AddScoped<IDomainEventHandler<CourseVersionPublished>, CourseVersionPublishedTranslator>();
        services.AddScoped<IDomainEventHandler<CourseVersionWithdrawn>, CourseVersionWithdrawnTranslator>();

        // Biblioteka: tłumacze zdarzeń na kontrakty.
        services.AddScoped<IDomainEventHandler<Progress.ContentOpened>, ContentOpenedTranslator>();
        services.AddScoped<IDomainEventHandler<Progress.ContentCompleted>, ContentCompletedTranslator>();
        services.AddScoped<IDomainEventHandler<Favorites.FavoriteAdded>, FavoriteAddedTranslator>();
        services.AddScoped<IDomainEventHandler<Ratings.ContentRated>, ContentRatedTranslator>();
        services.AddScoped<IDomainEventHandler<Enrollments.CourseEnrolled>, CourseEnrolledTranslator>();
        services.AddScoped<IDomainEventHandler<Enrollments.CourseCompleted>, CourseCompletedTranslator>();

        // Biblioteka: reakcje ukończenia w tej samej transakcji (postęp albo quiz → materiał → kurs; zapis na kurs → kurs).
        services.AddScoped<IDomainEventHandler<Progress.ProgressRecorded>, CompleteContentAfterProgress>();
        services.AddScoped<IDomainEventHandler<Quizzes.QuizPassed>, CompleteContentsRequiringPassedQuiz>();
        services.AddScoped<IDomainEventHandler<Progress.ContentCompleted>, CompleteCoursesTeachingCompletedContent>();
        services.AddScoped<IDomainEventHandler<Enrollments.CourseEnrolled>, CompleteCourseOfChangedEnrollment>();
        services.AddScoped<IDomainEventHandler<Enrollments.EnrollmentMoved>, CompleteCourseOfChangedEnrollment>();
        return services;
    }
}
