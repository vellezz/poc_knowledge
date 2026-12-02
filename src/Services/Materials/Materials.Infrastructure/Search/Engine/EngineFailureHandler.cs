using Materials.Application.Search;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Materials.Infrastructure.Search.Engine;

/// <summary>
/// Sits above the resilience pipeline (<see cref="MeilisearchResilience"/>) so callers see one exception for an engine
/// they cannot use: refused connection, network error, attempt or total timeout, open circuit and a 5xx left after the
/// retries all become <see cref="SearchUnavailableException"/> (503 <c>search_unavailable</c> in the Api). 4xx answers pass
/// through; the Meilisearch client turns them into its own error.
/// </summary>
public sealed class EngineFailureHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, cancellationToken);
        }
        catch (TimeoutRejectedException e)
        {
            throw new SearchUnavailableException($"Meilisearch nie odpowiedział w ciągu {e.Timeout}.", e);
        }
        catch (BrokenCircuitException e)
        {
            throw new SearchUnavailableException("Meilisearch niedostępny (wyłącznik otwarty).", e);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            throw new SearchUnavailableException("Meilisearch jest nieosiągalny.", e);
        }

        if ((int)response.StatusCode >= 500)
        {
            var status = (int)response.StatusCode;
            response.Dispose();
            throw new SearchUnavailableException($"Meilisearch odpowiedział statusem {status}.");
        }

        return response;
    }
}
