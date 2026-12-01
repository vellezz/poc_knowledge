using System.Security.Claims;
using Materials.Shared.Http;

namespace Materials.Shared.Auth;

/// <summary>Użytkownik zapisujący aktywność: <c>sub</c> (D4, do 64 znaków) i jedyne experience z tokenu BFF.</summary>
public sealed record ActivityUser(string UserId, string Experience)
{
    private const int MaxUserIdLength = 64;
    private static readonly object ItemKey = new();

    /// <summary>
    /// Filtr grupy <c>/v1/me</c> (po polityce <see cref="Policies.Reader"/>): token bez <c>sub</c> (albo z dłuższym niż
    /// 64 znaki) nie identyfikuje użytkownika, więc to 401; inna liczba experience niż jedno to 403, jak dla czytelnika.
    /// </summary>
    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var experiences = http.User.FindAll(Policies.Claims.Experience).Select(c => c.Value).ToList();
        if (experiences is not [{ Length: > 0 } experience])
        {
            return ApiProblems.Problem(StatusCodes.Status403Forbidden, ApiProblems.Forbidden, "Token musi nieść dokładnie jedno experience.");
        }

        if (http.User.FindFirstValue(Policies.Claims.Subject) is not { Length: > 0 and <= MaxUserIdLength } userId)
        {
            return ApiProblems.Problem(StatusCodes.Status401Unauthorized, ApiProblems.Unauthorized,
                "Zapis aktywności wymaga tokenu z identyfikatorem użytkownika (sub, do 64 znaków).");
        }

        http.Items[ItemKey] = new ActivityUser(userId, experience);
        return await next(context);
    }

    /// <summary>Użytkownik ustalony przez <see cref="Filter"/> dla bieżącego żądania.</summary>
    public static ActivityUser Of(HttpContext http)
        => http.Items[ItemKey] as ActivityUser
           ?? throw new InvalidOperationException("Endpoint aktywności bez filtra ActivityUser.");
}
