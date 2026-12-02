using System.Security.Claims;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Api.Auth;

/// <summary>
/// Użytkownik żądania HTTP: <c>sub</c> i zakresy z tokenu (<see cref="UserExtensions"/>). Bez <c>HttpContext</c> (praca w tle,
/// kontynuacja po zakończeniu żądania) to brak tożsamości: nieuwierzytelniony, bez zakresów. Api nie ma tożsamości
/// systemowej — komendy systemowe wysyła Worker (<see cref="SystemCurrentUser"/>).
/// </summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? User => accessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public string? Subject => IsAuthenticated ? User!.UserIdOrNull() : null;

    public bool HasScope(string scope) => IsAuthenticated && User!.HasScope(scope);
}
