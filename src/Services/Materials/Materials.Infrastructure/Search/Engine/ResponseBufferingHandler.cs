namespace Materials.Infrastructure.Search.Engine;

/// <summary>
/// Innermost handler of the Meilisearch client: reads the response body inside the attempt, so the attempt timeout also
/// covers a body that stalls after the headers.
/// </summary>
public sealed class ResponseBufferingHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        await response.Content.LoadIntoBufferAsync(cancellationToken);
        return response;
    }
}
