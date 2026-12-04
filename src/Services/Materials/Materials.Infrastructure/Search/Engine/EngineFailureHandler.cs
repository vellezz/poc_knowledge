using Materials.Infrastructure.Search;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Materials.Infrastructure.Search.Engine;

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
