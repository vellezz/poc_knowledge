using Materials.Catalog.Application.Search;
using Microsoft.Extensions.Options;

namespace Materials.Catalog.Infrastructure.Search.Engine;

/// <summary>
/// Najbliższy sieci element łańcucha klienta HTTP silnika: odmowa połączenia, błąd sieci, przekroczenie
/// <see cref="MeilisearchOptions.RequestTimeout"/> (łącznie z odczytem treści) i odpowiedź 5xx stają się
/// <see cref="SearchUnavailableException"/>. Odpowiedzi 4xx przechodzą dalej (klient Meilisearch zamienia je na swój błąd).
/// </summary>
public sealed class EngineFailureHandler(IOptions<MeilisearchOptions> options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var timeout = options.Value.RequestTimeout;
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);

        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, timeoutSource.Token);
            await response.Content.LoadIntoBufferAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SearchUnavailableException($"Meilisearch nie odpowiedział w ciągu {timeout}.", e);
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
