using Microsoft.Extensions.Options;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Wczytuje ciało odpowiedzi serwisu w obrębie próby potoku odporności (obsługa leży wewnątrz niego). Dzięki temu limit
/// czasu próby i całości obejmuje także ciało: serwis, który wyśle nagłówki i zamilknie, kończy się 504
/// <c>downstream.timeout</c>, a zerwane w trakcie ciało — 503 <c>downstream.unavailable</c>; oba zanim BFF zacznie
/// odpowiadać klientowi. Wczytywanie ma górną granicę (<see cref="MaterialsServiceOptions.MaxResponseBodyBytes"/>):
/// większe ciało → <see cref="DownstreamResponseTooLargeException"/> (502 <c>downstream.response_too_large</c>). Bajty
/// odpowiedzi się nie zmieniają.
/// </summary>
public sealed class ResponseBufferingHandler(IOptions<MaterialsServiceOptions> options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var limit = options.Value.MaxResponseBodyBytes;
        var response = await base.SendAsync(request, cancellationToken);
        try
        {
            if (response.Content.Headers.ContentLength > limit)
            {
                throw new DownstreamResponseTooLargeException(limit);
            }

            using var buffer = new MemoryStream();
            await using (var body = await response.Content.ReadAsStreamAsync(cancellationToken))
            {
                var chunk = new byte[81920];
                int read;
                while ((read = await body.ReadAsync(chunk, cancellationToken)) > 0)
                {
                    if (buffer.Length + read > limit)
                    {
                        throw new DownstreamResponseTooLargeException(limit);
                    }

                    buffer.Write(chunk, 0, read);
                }
            }

            // Bufor strumienia bez kopii; nagłówki treści przepisane takie, jakie były (Content-Length tylko, jeśli serwis go podał).
            var buffered = new BufferedResponseContent(buffer.GetBuffer(), (int)buffer.Length);
            foreach (var header in response.Content.Headers)
            {
                buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            response.Content.Dispose();
            response.Content = buffered;
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
