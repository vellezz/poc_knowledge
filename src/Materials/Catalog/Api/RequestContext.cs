using System.Security.Claims;
using System.Text.RegularExpressions;
using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;

namespace Materials.Catalog.Api;

/// <summary>
/// Kontekst żądania czytelnika ustalany raz, w filtrze grupy <c>/v1</c>: experience z claimu tokenu (D4), język
/// z nagłówka <c>Accept-Language</c> (dokładnie jeden kod, bez listy i wag; istnienie w słowniku sprawdza moduł),
/// użytkownik z <c>sub</c>, jeśli jest. Endpoint czyta go przez <see cref="Of"/> i przekazuje do zapytań wprost.
/// </summary>
public static partial class RequestContext
{
    private static readonly object ItemKey = new();

    [GeneratedRegex("^[a-z0-9-]{1,10}$")]
    private static partial Regex LanguageCode();

    /// <summary>Filtr endpointów czytelnika: zła lub brakująca wartość kończy żądanie problemem, zanim zawoła handler.</summary>
    public static async ValueTask<object?> Filter(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var experiences = http.User.FindAll(Policies.Claims.Experience).Select(c => c.Value).ToList();
        if (experiences is not [{ Length: > 0 } experience])
        {
            return ApiProblems.Problem(StatusCodes.Status403Forbidden, ApiProblems.Forbidden, "Token musi nieść dokładnie jedno experience.");
        }

        var languages = http.Request.Headers.AcceptLanguage;
        if (languages.Count != 1 || languages[0] is not { } language || !LanguageCode().IsMatch(language))
        {
            return ApiProblems.Problem(StatusCodes.Status400BadRequest, CatalogErrors.InvalidLanguage,
                "Nagłówek Accept-Language musi zawierać dokładnie jeden kod języka ze słownika (np. pl), bez listy i wag.");
        }

        http.Items[ItemKey] = new ReaderContext(experience, language, http.User.FindFirstValue(Policies.Claims.Subject));
        return await next(context);
    }

    /// <summary>Kontekst ustalony przez <see cref="Filter"/> dla bieżącego żądania.</summary>
    public static ReaderContext Of(HttpContext http)
        => http.Items[ItemKey] as ReaderContext
           ?? throw new InvalidOperationException("Endpoint czytelnika bez filtra RequestContext.");

    /// <summary>Grupa endpointów czytelnika: polityka <see cref="Policies.Reader"/> i filtr kontekstu.</summary>
    public static RouteGroupBuilder MapReaderGroup(this IEndpointRouteBuilder app)
        => app.MapGroup("/v1").RequireAuthorization(Policies.Reader).AddEndpointFilter(Filter);
}
