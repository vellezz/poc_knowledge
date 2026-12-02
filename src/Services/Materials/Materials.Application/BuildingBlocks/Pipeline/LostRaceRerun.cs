using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.DependencyInjection;
using Polly.Retry;

namespace Materials.Application.BuildingBlocks.Pipeline;

internal static class LostRaceRerun
{
    public const string PipelineKey = "materials-lost-race-rerun";

    public const int MaxAttempts = 3;

    public static void Configure(ResiliencePipelineBuilder pipeline, AddResiliencePipelineContext<string> context)
    {
        var persistence = context.ServiceProvider.GetRequiredService<IPersistenceErrors>();
        pipeline.AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = MaxAttempts - 1,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromMilliseconds(20),
            UseJitter = true,
            ShouldHandle = args => ValueTask.FromResult(args.Outcome.Exception is { } exception && IsLostRace(persistence, exception)),
        });
    }

    public static bool IsLostRace(IPersistenceErrors persistence, Exception exception)
        => persistence.IsStaleWrite(exception) || persistence.IsUniqueViolation(exception);
}
