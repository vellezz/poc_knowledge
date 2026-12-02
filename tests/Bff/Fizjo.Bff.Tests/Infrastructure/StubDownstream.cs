using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Fizjo.Bff.Tests.Infrastructure;

/// <summary>Atrapa serwisu na poziomie transportu: zapamiętuje żądania BFF-a i odpowiada podanym JSON-em.</summary>
public sealed class StubDownstream(HttpStatusCode status, string json, string mediaType = "application/json") : HttpMessageHandler
{
    public ConcurrentQueue<RecordedRequest> Requests { get; } = new();

    public RecordedRequest Last => Requests.Last();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body));
        return new HttpResponseMessage(status)
        {
            RequestMessage = request,
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)) { Headers = { { "Content-Type", mediaType } } },
        };
    }
}
