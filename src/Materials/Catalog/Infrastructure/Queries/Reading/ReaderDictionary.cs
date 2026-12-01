using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Queries.Reading;

/// <summary>
/// Experience i język żądania czytelnika ze słowników (bez wartości zastępczych). Jeden na żądanie (scoped): sprawdzenie
/// parametrów przed handlerem (<see cref="CheckAsync"/>) czyta oba słowniki jednym zapytaniem i zapamiętuje wiersz
/// języka, więc handler, który potrzebuje języka (kolacja sortowania), nie pyta bazy drugi raz.
/// </summary>
public sealed class ReaderDictionary(CatalogDbContext db)
{
    private readonly Dictionary<string, Language?> _languages = new(StringComparer.Ordinal);

    /// <summary>
    /// Kolejność: experience (brak, format kodu, słownik) → <c>invalid_experience</c>, potem język, gdy wymagany
    /// (brak, format kodu, słownik) → <c>invalid_language</c>. <c>null</c>, gdy oba w porządku.
    /// </summary>
    public async Task<Failure?> CheckAsync(string? experience, string? language, bool languageRequired, CancellationToken ct)
    {
        if (!CodeFormat.IsWellFormed(experience))
        {
            return ExperienceFailure(experience);
        }

        if (!languageRequired)
        {
            return await db.Experiences.AsNoTracking().AnyAsync(e => e.Code == experience, ct) ? null : ExperienceFailure(experience);
        }

        var wellFormedLanguage = CodeFormat.IsWellFormed(language, LanguageCode.MaxLength) ? language : null;
        var found = await db.Experiences.AsNoTracking()
            .Where(e => e.Code == experience)
            .Select(e => new { Language = db.Languages.AsNoTracking().FirstOrDefault(l => l.Code == wellFormedLanguage) })
            .SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return ExperienceFailure(experience);
        }

        if (wellFormedLanguage is null)
        {
            return LanguageFailure(language);
        }

        _languages[wellFormedLanguage] = found.Language;
        return found.Language is null ? LanguageFailure(language) : null;
    }

    /// <summary>Język ze słownika (daje kolację do sortowania); nieznany to <c>invalid_language</c>.</summary>
    public async Task<Result<Language>> FindLanguageAsync(string code, CancellationToken ct)
    {
        if (!_languages.TryGetValue(code, out var language))
        {
            language = await db.Languages.AsNoTracking().SingleOrDefaultAsync(l => l.Code == code, ct);
            _languages[code] = language;
        }

        return language is null ? LanguageFailure(code) : language;
    }

    private static Failure ExperienceFailure(string? code)
        => string.IsNullOrEmpty(code)
            ? Failure.BadRequest(CatalogErrors.InvalidExperience, "Parametr experience (kod ze słownika experience) jest wymagany.")
            : Failure.BadRequest(CatalogErrors.InvalidExperience, $"Experience '{code}' nie istnieje w słowniku experience.");

    private static Failure LanguageFailure(string? code)
        => string.IsNullOrEmpty(code)
            ? Failure.BadRequest(CatalogErrors.InvalidLanguage, "Parametr language (kod ze słownika języków) jest wymagany.")
            : Failure.BadRequest(CatalogErrors.InvalidLanguage, $"Język '{code}' nie istnieje w słowniku języków.");
}
