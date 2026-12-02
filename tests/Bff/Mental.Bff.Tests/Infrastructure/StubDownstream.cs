using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Mental.Bff.Tests.Infrastructure;

/// <summary>
/// Atrapa serwisu na poziomie transportu (główna obsługa HTTP klienta serwisu w BFF-ie): liczy wywołania, zapamiętuje
/// żądania i odpowiada tym, co poda test — odpowiedzią, wyjątkiem albo opóźnieniem.
/// </summary>
public sealed class StubDownstream(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    private int _calls;

    public int Calls => _calls;

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public RecordedRequest Last => Requests.Last();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(),
            request.Headers.TryGetValues("If-Match", out var ifMatch) ? string.Join(",", ifMatch) : null, body));
        var response = await respond(request, cancellationToken);
        response.RequestMessage = request; // jak prawdziwy transport (Refit buduje z niego błąd odpowiedzi)
        return response;
    }

    /// <summary>Odpowiedź o podanym statusie i ciele (bajty dokładnie te z tekstu, UTF-8).</summary>
    public static StubDownstream Json(HttpStatusCode status, string json, string mediaType = "application/json")
        => new((_, _) => Task.FromResult(Response(status, json, mediaType)));

    public static HttpResponseMessage Response(HttpStatusCode status, string json, string mediaType = "application/json")
        => new(status) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)) { Headers = { { "Content-Type", mediaType } } } };
}
