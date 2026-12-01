namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Wczytuje ciało odpowiedzi serwisu w obrębie próby potoku odporności (obsługa leży wewnątrz niego). Dzięki temu limit
/// czasu próby i całości obejmuje także ciało: serwis, który wyśle nagłówki i zamilknie, kończy się 504
/// <c>downstream.timeout</c>, a zerwane w trakcie ciało — 503 <c>downstream.unavailable</c>; oba zanim BFF zacznie
/// odpowiadać klientowi. Odpowiedzi serwisu to JSON o ograniczonym rozmiarze, więc buforowanie jest tanie; bajty się nie
/// zmieniają.
/// </summary>
public sealed class ResponseBufferingHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        try
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
