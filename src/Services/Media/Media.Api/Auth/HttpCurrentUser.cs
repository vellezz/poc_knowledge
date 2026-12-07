using Media.Application.Security;

namespace Media.Api.Auth;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? Subject => accessor.HttpContext?.User is { Identity.IsAuthenticated: true } user ? user.UserIdOrNull() : null;
}
