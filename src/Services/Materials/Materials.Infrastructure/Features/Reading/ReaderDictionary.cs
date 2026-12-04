using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class ReaderDictionary(MaterialsDbContext db)
{
    public async Task<Result<ReaderContext>> CheckAsync(string? experience, string? language, CancellationToken ct)
    {
        if (!ExperienceCode.Create(experience, "experience").TryGetValue(out var experienceCode, out var invalidExperience)) return RequestCodeErrors.InvalidExperience(invalidExperience);
        if (!LanguageCode.Create(language, "language").TryGetValue(out var languageCode, out var invalidLanguage))
            return await db.Experiences.AsNoTracking().AnyAsync(e => e.Code == experienceCode, ct)
                ? RequestCodeErrors.InvalidLanguage(invalidLanguage)
                : RequestCodeErrors.UnknownExperience(experienceCode);

        var found = await db.Experiences.AsNoTracking()
            .Where(e => e.Code == experienceCode)
            .Select(e => new { Language = db.Languages.Where(l => l.Code == languageCode).Select(l => new { l.Code, l.Collation }).FirstOrDefault() })
            .SingleOrDefaultAsync(ct);
        if (found is null) return RequestCodeErrors.UnknownExperience(experienceCode);
        if (found.Language is not { } row) return RequestCodeErrors.UnknownLanguage(languageCode);
        return new ReaderContext(experienceCode, row.Code, row.Collation.Value);
    }
}
