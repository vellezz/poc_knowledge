using Polly;
using Polly.Retry;

namespace Materials.Application.BuildingBlocks.Pipeline;

internal static class LostRaceRerun
{
    public const string PipelineKey = "materials-lost-race-rerun";

    public const int MaxAttempts = 3;

    public static void Configure(ResiliencePipelineBuilder pipeline)
        => pipeline.AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = MaxAttempts - 1,
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromMilliseconds(20),
            UseJitter = true,
            ShouldHandle = new PredicateBuilder().Handle<ConcurrencyConflictException>(),
        });
}
