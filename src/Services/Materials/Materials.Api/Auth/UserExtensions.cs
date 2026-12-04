using System.Security.Claims;

namespace Materials.Api.Auth;

public static class UserExtensions
{
    public static string? UserIdOrNull(this ClaimsPrincipal user) => user.FindFirstValue(JwtClaims.Subject);

    public static bool HasScope(this ClaimsPrincipal user, string scope)
        => user.FindAll(JwtClaims.Scope)
            .Any(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(scope, StringComparer.Ordinal));
}
