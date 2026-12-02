using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Admin.Bff.Tests.Infrastructure;

/// <summary>
/// Atrapa serwisu na poziomie transportu (główna obsługa HTTP klienta serwisu w BFF-ie): liczy wywołania, zapamiętuje
/// żądania i odpowiada tym, co poda test — odpowiedzią albo wyjątkiem.
/// </summary>
public sealed class StubDownstream(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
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
        var response = respond(request);
        response.RequestMessage = request;
        return response;
    }

    /// <summary>Odpowiedź o podanym statusie, ciele (bajty dokładnie te z tekstu, UTF-8), opcjonalnym <c>ETag</c> i <c>Location</c>.</summary>
    public static StubDownstream Json(
        HttpStatusCode status, string json, string mediaType = "application/json", string? etag = null, string? location = null)
        => new(_ =>
        {
            var response = new HttpResponseMessage(status);
            if (json.Length > 0)
                response.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)) { Headers = { { "Content-Type", mediaType } } };
            if (etag is not null)
                response.Headers.TryAddWithoutValidation("ETag", etag);
            if (location is not null)
                response.Headers.TryAddWithoutValidation("Location", location);
            return response;
        });
}
