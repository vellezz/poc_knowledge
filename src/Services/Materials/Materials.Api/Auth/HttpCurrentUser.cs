using System.Security.Claims;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Api.Auth;

/// <summary>
/// Użytkownik żądania HTTP: <c>sub</c> i zakresy z tokenu (<see cref="UserExtensions"/>). Poza żądaniem HTTP (konsumenci
/// komunikatów i praca w tle hosta, do czasu przeniesienia ich do Workera) to tożsamość systemowa: uwierzytelniona, ze
/// wszystkimi zakresami i bez <c>sub</c>.
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User is not { } user || user.Identity?.IsAuthenticated == true;

    public string? Subject => User?.UserIdOrNull();

    public bool HasScope(string scope) => User is not { } user || user.HasScope(scope);
}
