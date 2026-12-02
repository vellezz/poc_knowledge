using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Materials.Infrastructure.Search.Engine;

/// <summary>
/// Polly v8 pipeline of the Meilisearch HTTP client (outermost first): total timeout, retry, circuit breaker, attempt
/// timeout. The attempt timeout is <see cref="MeilisearchOptions.RequestTimeout"/>, the total one twice that.
/// </summary>
/// <remarks>
/// Only idempotent reads are retried: <c>GET</c> and the federated <c>POST /multi-search</c>. Index writes are not retried
/// here because the message consumer that issued them already retries the whole reconciliation. The breaker counts
/// transient failures (network, timeouts, 5xx, 408, 429) of every request, so an outage makes searches and indexing fail
/// fast instead of waiting for timeouts.
/// </remarks>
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
