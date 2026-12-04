using System.Security.Claims;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Api.Auth;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    private bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public string? Subject => IsAuthenticated ? User!.UserIdOrNull() : null;

    public bool HasScope(string scope) => IsAuthenticated && User!.HasScope(scope);
}
