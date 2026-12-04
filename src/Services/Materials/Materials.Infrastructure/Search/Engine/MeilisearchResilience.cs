using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Materials.Infrastructure.Search.Engine;

public static class MeilisearchResilience
{
    public const string PipelineName = "meilisearch";

    public static void Configure(ResiliencePipelineBuilder<HttpResponseMessage> pipeline, ResilienceHandlerContext context)
    {
        var attemptTimeout = context.ServiceProvider.GetRequiredService<IOptions<MeilisearchOptions>>().Value.RequestTimeout;
        pipeline
            .AddTimeout(attemptTimeout * 2)
            .AddRetry(new HttpRetryStrategyOptions
            {
                MaxRetryAttempts = 2,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromMilliseconds(100),
                UseJitter = true,
                ShouldHandle = args => ValueTask.FromResult(
                    IsIdempotentRead(args.Context.GetRequestMessage()) && HttpClientResiliencePredicates.IsTransient(args.Outcome)),
            })
            .AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
            {
                FailureRatio = 0.5,
                MinimumThroughput = 10,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(15),
            })
            .AddTimeout(attemptTimeout);
    }

    private static bool IsIdempotentRead(HttpRequestMessage? request)
        => request is not null
           && (request.Method == HttpMethod.Get
               || (request.Method == HttpMethod.Post && request.RequestUri?.AbsolutePath.EndsWith("/multi-search", StringComparison.Ordinal) == true));
}
