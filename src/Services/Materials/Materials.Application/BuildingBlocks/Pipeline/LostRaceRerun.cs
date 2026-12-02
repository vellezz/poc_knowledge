using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.DependencyInjection;
using Polly.Retry;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Polly retry pipeline that re-runs an <see cref="IRerunnableCommand"/> after it lost a write race (stale
/// <c>rowversion</c> or unique index). Which exceptions count is decided by <see cref="IPersistenceErrors"/>, so the
/// application never sees provider types; anything else (e.g. a deadlock victim) is not retried here.
/// </summary>
internal static class LostRaceRerun
{
    public const string PipelineKey = "materials-lost-race-rerun";

    /// <summary>The first run plus two reruns.</summary>
    public const int MaxAttempts = 3;

    public static void Configure(ResiliencePipelineBuilder pipeline, AddResiliencePipelineContext<string> context)
    {
        var persistence = context.ServiceProvider.GetRequiredService<IPersistenceErrors>();
        pipeline.AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = MaxAttempts - 1,
            // Short and jittered: concurrent losers should not collide again on the same rows.
            BackoffType = DelayBackoffType.Exponential,
            Delay = TimeSpan.FromMilliseconds(20),
            UseJitter = true,
            ShouldHandle = args => ValueTask.FromResult(args.Outcome.Exception is { } exception && IsLostRace(persistence, exception)),
        });
    }

    public static bool IsLostRace(IPersistenceErrors persistence, Exception exception)
        => persistence.IsStaleWrite(exception) || persistence.IsUniqueViolation(exception);
}
