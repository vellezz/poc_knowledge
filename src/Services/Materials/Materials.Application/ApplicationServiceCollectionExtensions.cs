using FluentValidation;
using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Features.Library.ClientEvents;
using Materials.Application.Features.Library.Completion;
using Materials.Domain.Common;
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
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ClientEventIdempotencyBehavior<,>));
        services.AddResiliencePipeline(LostRaceRerun.PipelineKey, LostRaceRerun.Configure);
        services.AddValidatorsFromAssembly(typeof(MaterialsApplication).Assembly, includeInternalTypes: true);

        services.AddScoped<ReferenceCheck>();
        services.AddScoped<CourseCompletion>();
        services.AddScoped<ContentCompletionByQuiz>();
        return services;
    }
}
