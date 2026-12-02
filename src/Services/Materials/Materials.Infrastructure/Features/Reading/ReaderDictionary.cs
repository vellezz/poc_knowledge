using Materials.Application.BuildingBlocks.RequestCodes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class ReaderDictionary(MaterialsDbContext db)
{
    public async Task<Result<ReaderContext>> CheckAsync(ExperienceCode? experience, LanguageCode? language, CancellationToken ct)
    {
        if (experience is not { } experienceCode) return RequestCodeErrors.InvalidExperience(experience);
        if (language is not { } languageCode)
            return await db.Experiences.AsNoTracking().AnyAsync(e => e.Code == experienceCode, ct)
                ? RequestCodeErrors.InvalidLanguage(language)
                : RequestCodeErrors.InvalidExperience(experience);

        var found = await db.Experiences.AsNoTracking()
            .Where(e => e.Code == experienceCode)
            .Select(e => new { Language = db.Languages.Where(l => l.Code == languageCode).Select(l => new { l.Code, l.Collation }).FirstOrDefault() })
            .SingleOrDefaultAsync(ct);
        if (found is null) return RequestCodeErrors.InvalidExperience(experience);
        if (found.Language is not { } row) return RequestCodeErrors.InvalidLanguage(language);
        return new ReaderContext(experienceCode, row.Code, row.Collation.Value);
    }
}
