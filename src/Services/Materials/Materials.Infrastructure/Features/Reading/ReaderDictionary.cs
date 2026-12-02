using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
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
    /// Kolejność: experience (brak albo zły format — <c>null</c>, potem słownik) → 400 <c>invalid_experience</c>, potem język
    /// (tak samo) → 400 <c>invalid_language</c>. Oba słowniki czyta jedno zapytanie; wynik niesie kolację języka.
    /// </summary>
    public async Task<Result<ReaderContext>> CheckAsync(ExperienceCode? experience, LanguageCode? language, CancellationToken ct)
    {
        if (experience is not { } experienceCode) return RequestCodeErrors.InvalidExperience(experience);
        if (language is not { } languageCode)
            return await db.Experiences.AsNoTracking().AnyAsync(e => e.Code == experienceCode, ct)
                ? RequestCodeErrors.InvalidLanguage(language)
                : RequestCodeErrors.InvalidExperience(experience);
        var found = await db.Experiences.AsNoTracking()
            .Where(e => e.Code == experienceCode)
            .Select(e => new { Language = db.Languages.AsNoTracking().FirstOrDefault(l => l.Code == languageCode) })
            .SingleOrDefaultAsync(ct);
        if (found is null) return RequestCodeErrors.InvalidExperience(experience);
        if (found.Language is not { } row) return RequestCodeErrors.InvalidLanguage(language);
        return new ReaderContext(experienceCode, row.Code, row.Collation);
    }
}
