using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Materials.Catalog.Infrastructure.Search;

/// <summary>Silnik wyszukiwania odpowiada (<c>GET /health</c> Meilisearch przez klienta indeksu, z jego limitem czasu).</summary>
public sealed class MeilisearchHealthCheck(IHttpClientFactory httpClients) : IHealthCheck
{
    public const string Name = "meilisearch";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await httpClients.CreateClient(MeilisearchIndex.HttpClientName).GetAsync("health", cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : new HealthCheckResult(context.Registration.FailureStatus, $"Meilisearch odpowiedział {(int)response.StatusCode}.");
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "Meilisearch niedostępny.", e);
        }
    }
}
