using FluentValidation;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.Library.Completion;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Polly;

namespace Materials.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(MaterialsApplication).Assembly));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        services.AddResiliencePipeline(LostRaceRerun.PipelineKey, LostRaceRerun.Configure);
        services.AddValidatorsFromAssembly(
            typeof(MaterialsApplication).Assembly,
            filter: validator => typeof(IBaseRequest).IsAssignableFrom(validator.InterfaceType.GetGenericArguments()[0]),
            includeInternalTypes: true);

        services.AddScoped<CourseCompletion>();
        services.AddScoped<ContentCompletionByQuiz>();
        return services;
    }
}
