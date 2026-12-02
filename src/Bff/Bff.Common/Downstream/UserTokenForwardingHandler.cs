using Microsoft.AspNetCore.Http;

namespace Bff.Common.Downstream;

public sealed class UserTokenForwardingHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove("Authorization");
        if (accessor.HttpContext?.Request.Headers.Authorization is { Count: > 0 } authorization)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization.ToString());
        }

        return base.SendAsync(request, cancellationToken);
    }
}
