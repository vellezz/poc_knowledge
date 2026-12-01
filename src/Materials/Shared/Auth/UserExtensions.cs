using System.Security.Claims;

namespace Materials.Shared.Auth;

public static class UserExtensions
{
    /// <summary>Identyfikator działającego użytkownika: claim <c>sub</c> (D4).</summary>
    public static string UserId(this ClaimsPrincipal user)
        => user.FindFirstValue(Policies.Claims.Subject)
           ?? throw new InvalidOperationException("Uwierzytelniony token nie ma claimu sub.");

    /// <summary>Rola panelu z claimu <c>role</c> (pusta, gdy jej nie ma); o uprawnieniu do przejścia rozstrzyga obieg.</summary>
    public static string PanelRole(this ClaimsPrincipal user)
        => user.FindFirstValue(Policies.Claims.Role) ?? string.Empty;
}
