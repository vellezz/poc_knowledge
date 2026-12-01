using System.Security.Claims;
using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;

namespace Materials.Catalog.Api;

/// <summary>Parametry odczytu czytelnika (już sprawdzone) → kontekst zapytań Katalogu.</summary>
public static class ReaderParametersExtensions
{
    /// <summary>Experience i język z parametrów żądania, użytkownik z <c>sub</c> tokenu (jeśli jest).</summary>
    public static ReaderContext ToContext(this ReaderParameters parameters, ClaimsPrincipal user)
        => new(parameters.CheckedExperience(), parameters.CheckedLanguage(), user.UserIdOrNull());
}
