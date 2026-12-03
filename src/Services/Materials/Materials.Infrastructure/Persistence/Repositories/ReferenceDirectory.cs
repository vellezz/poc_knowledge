using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class ReferenceDirectory(MaterialsDbContext db) : IReferenceDirectory
{
    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct) => db.Languages.AnyAsync(l => l.Code == code, ct);

    public async Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct)
        => (await db.Experiences.Where(e => codes.Contains(e.Code)).Select(e => e.Code).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlySet<DictionaryCode>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct)
        => (await db.Tags.Where(t => t.Language == language && codes.Contains(t.Code)).Select(t => t.Code).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlySet<DictionaryCode>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<DictionaryCode> codes, CancellationToken ct)
        => (await db.People.Where(p => p.Language == language && codes.Contains(p.Code)).Select(p => p.Code).ToListAsync(ct)).ToHashSet();

    // Codes written in a body are matched as text: markup accepts any letter case, so they are not dictionary codes or slugs yet.
    public async Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
        => (await db.Terms.Where(t => t.Language == language && codes.Contains((string)t.Code)).Select(t => t.Code).ToListAsync(ct))
            .Select(c => c.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct)
        => (await db.Contents.Where(c => slugs.Contains((string)c.Slug)).Select(c => c.Slug).ToListAsync(ct))
            .Select(s => s.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlySet<ContentId>> ExistingContentsAsync(IReadOnlyCollection<ContentId> contentIds, CancellationToken ct)
        => (await db.Contents.AsNoTracking().Where(c => contentIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct)).ToHashSet();
}
