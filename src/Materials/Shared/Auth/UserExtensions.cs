using System.Security.Claims;

namespace Materials.Shared.Auth;

/// <summary>Tożsamość i zakresy z tokenu użytkownika — jedyne miejsce, które czyta claimy.</summary>
public static class UserExtensions
{
    /// <summary>Identyfikator działającego użytkownika: claim <c>sub</c>.</summary>
    public static string UserId(this ClaimsPrincipal user)
        => user.FindFirstValue(JwtClaims.Subject)
           ?? throw new InvalidOperationException("Uwierzytelniony token nie ma claimu sub.");

    /// <summary>Identyfikator użytkownika z <c>sub</c> albo <c>null</c>, gdy tokenu nie ma albo nie niesie <c>sub</c>.</summary>
    public static string? UserIdOrNull(this ClaimsPrincipal user) => user.FindFirstValue(JwtClaims.Subject);

    /// <summary>
    /// Czy token niesie zakres: claim <c>scope</c> to lista rozdzielona spacją (dopuszczalnie kilka takich claimów);
    /// porównanie dokładne, z rozróżnianiem wielkości liter.
    /// </summary>
    public static bool HasScope(this ClaimsPrincipal user, string scope)
        => user.FindAll(JwtClaims.Scope)
            .Any(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Contains(scope, StringComparer.Ordinal));
}
