using System.Collections.Concurrent;

namespace Bff.Tests.Infrastructure;

/// <summary>
/// Atrapa serwisu na poziomie transportu (główna obsługa HTTP klienta serwisu w BFF-ie): liczy wywołania, zapamiętuje
/// żądania (adres, nagłówki, bajty ciała) i odpowiada tym, co poda test — odpowiedzią, wyjątkiem albo opóźnieniem.
/// Do sprawdzania tego, czego prawdziwy serwis nie wywoła na żądanie (awarie, nieznane pola, 422 na odczycie).
/// </summary>
public sealed class StubDownstream(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    private int _calls;

    public int Calls => _calls;

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        var body = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(
            request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.ToString(), body));
        return await respond(request, cancellationToken);
    }

    /// <summary>Odpowiedź JSON o podanym statusie i ciele (bajty dokładnie te z tekstu, UTF-8).</summary>
    public static StubDownstream Json(System.Net.HttpStatusCode status, string json, string mediaType = "application/json")
        => new((_, _) => Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(json)) { Headers = { { "Content-Type", mediaType } } },
        }));
}
