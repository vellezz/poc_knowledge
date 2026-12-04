using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Bff.Tests;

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

    public static StubDownstream Json(
        HttpStatusCode status, string json, string mediaType = "application/json", string? etag = null, string? location = null)
        => new((_, _) =>
        {
            var response = Response(status, json, mediaType);
            if (etag is not null)
                response.Headers.TryAddWithoutValidation("ETag", etag);
            if (location is not null)
                response.Headers.TryAddWithoutValidation("Location", location);
            return Task.FromResult(response);
        });

    public static HttpResponseMessage Response(HttpStatusCode status, string json, string mediaType = "application/json")
    {
        var response = new HttpResponseMessage(status);
        if (json.Length > 0)
            response.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)) { Headers = { { "Content-Type", mediaType } } };
        return response;
    }
}
