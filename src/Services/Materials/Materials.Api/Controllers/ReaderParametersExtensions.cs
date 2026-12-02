using System.Security.Claims;
using Materials.Api.Auth;
using Materials.Api.Http;
using Materials.Application.Features.Reading;

namespace Materials.Api.Controllers;

/// <summary>Parametry odczytu czytelnika (już sprawdzone) → kontekst zapytań Katalogu.</summary>
public static class ReaderParametersExtensions
{
    /// <summary>Experience i język z parametrów żądania, użytkownik z <c>sub</c> tokenu (jeśli jest).</summary>
    public static ReaderContext ToContext(this ReaderParameters parameters, ClaimsPrincipal user)
        => new(parameters.CheckedExperience(), parameters.CheckedLanguage(), user.UserIdOrNull());
}
