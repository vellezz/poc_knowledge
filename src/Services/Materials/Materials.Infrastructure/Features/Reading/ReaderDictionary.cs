using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Experience i język żądania czytelnika ze słowników (bez wartości zastępczych) — pierwszy strażnik każdego handlera
/// odczytu czytelnika.
/// </summary>
internal sealed class ReaderDictionary(MaterialsReadDbContext db)
{
    /// <summary>
    /// Kolejność: experience (brak, format kodu, słownik) → 400 <c>invalid_experience</c>, potem język (brak, format kodu,
    /// słownik) → 400 <c>invalid_language</c>. Oba słowniki czyta jedno zapytanie; wynik niesie kolację języka.
    /// </summary>
    public async Task<Result<ReaderContext>> CheckAsync(string? experience, string? language, CancellationToken ct)
    {
        if (experience is null || !CodeFormat.IsWellFormed(experience)) return RequestCodeErrors.InvalidExperience(experience);
        var wellFormedLanguage = CodeFormat.IsWellFormed(language, LanguageCode.MaxLength) ? language : null;
        var found = await db.Experiences.AsNoTracking()
            .Where(e => e.Code == experience)
            .Select(e => new { Language = db.Languages.AsNoTracking().FirstOrDefault(l => l.Code == wellFormedLanguage) })
            .SingleOrDefaultAsync(ct);
        if (found is null) return RequestCodeErrors.InvalidExperience(experience);
        if (found.Language is not { } row) return RequestCodeErrors.InvalidLanguage(language);
        return new ReaderContext(experience, row.Code, row.Collation);
    }
}
