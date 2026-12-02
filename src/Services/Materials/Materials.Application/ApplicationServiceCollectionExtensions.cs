using FluentValidation;
using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.Library.Completion;
using Materials.Application.IntegrationEvents;
using Materials.Domain.ContentVersions.Events;
using Materials.Domain.CourseVersions.Events;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Enrollments = Materials.Domain.Library.Enrollments.Events;
using Favorites = Materials.Domain.Library.Favorites.Events;
using Progress = Materials.Domain.Library.Progress.Events;
using Ratings = Materials.Domain.Library.Ratings.Events;

namespace Materials.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MaterialsApplication).Assembly));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        services.AddResiliencePipeline(LostRaceRerun.PipelineKey, LostRaceRerun.Configure);
        services.AddValidatorsFromAssembly(
            typeof(MaterialsApplication).Assembly,
            filter: validator => typeof(IBaseRequest).IsAssignableFrom(validator.InterfaceType.GetGenericArguments()[0]),
            includeInternalTypes: true);

        services.AddScoped<IDomainEventHandler<ContentVersionPublished>, ContentVersionPublishedTranslator>();
        services.AddScoped<IDomainEventHandler<ContentVersionWithdrawn>, ContentVersionWithdrawnTranslator>();
        services.AddScoped<IDomainEventHandler<CourseVersionPublished>, CourseVersionPublishedTranslator>();
        services.AddScoped<IDomainEventHandler<CourseVersionWithdrawn>, CourseVersionWithdrawnTranslator>();

        services.AddScoped<IDomainEventHandler<Progress.ContentOpened>, ContentOpenedTranslator>();
        services.AddScoped<IDomainEventHandler<Progress.ContentCompleted>, ContentCompletedTranslator>();
        services.AddScoped<IDomainEventHandler<Favorites.FavoriteAdded>, FavoriteAddedTranslator>();
        services.AddScoped<IDomainEventHandler<Ratings.ContentRated>, ContentRatedTranslator>();
        services.AddScoped<IDomainEventHandler<Enrollments.CourseEnrolled>, CourseEnrolledTranslator>();
        services.AddScoped<IDomainEventHandler<Enrollments.CourseCompleted>, CourseCompletedTranslator>();

        services.AddScoped<CourseCompletion>();
        services.AddScoped<ContentCompletionByQuiz>();
        return services;
    }
}
