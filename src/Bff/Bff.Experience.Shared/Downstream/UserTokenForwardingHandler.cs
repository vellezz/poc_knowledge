using Microsoft.AspNetCore.Http;

namespace Bff.Experience.Shared.Downstream;

/// <summary>
/// Przekazuje nagłówek <c>Authorization</c> żądania klienta do serwisu bez zmian (token użytkownika; serwis sam go
/// waliduje i bierze użytkownika z <c>sub</c>). BFF nie wystawia własnych tokenów i nie dopisuje tożsamości.
/// </summary>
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
