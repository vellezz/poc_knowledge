using System.Security.Claims;
using Materials.Shared.Http;

namespace Materials.Shared.Auth;

/// <summary>Użytkownik żądania <c>/v1/me</c>: wyłącznie <c>sub</c> tokenu (do 64 znaków), nigdy wartość z treści, ścieżki ani nagłówków.</summary>
public sealed record ActivityUser(string UserId)
{
    private const int MaxUserIdLength = 64;
    private static readonly object ItemKey = new();

    /// <summary>
    /// Ustala użytkownika żądania <c>/v1/me</c> (po polityce zakresu <c>materials.activity</c>) albo zwraca problem: token
    /// bez <c>sub</c> (albo z dłuższym niż 64 znaki) nie identyfikuje użytkownika, więc to 401.
    /// </summary>
    public static IResult? TryEstablish(HttpContext http)
    {
        if (http.User.FindFirstValue(JwtClaims.Subject) is not { Length: > 0 and <= MaxUserIdLength } userId)
        {
            return ApiProblems.Problem(StatusCodes.Status401Unauthorized, ApiProblems.Unauthorized,
                "Dane użytkownika wymagają tokenu z identyfikatorem użytkownika (sub, do 64 znaków).");
        }

        http.Items[ItemKey] = new ActivityUser(userId);
        return null;
    }

    /// <summary>Użytkownik ustalony przez <see cref="TryEstablish"/> dla bieżącego żądania.</summary>
    public static ActivityUser Of(HttpContext http)
        => http.Items[ItemKey] as ActivityUser
           ?? throw new InvalidOperationException("Akcja aktywności bez filtra ActivityUserRequest.");
}
