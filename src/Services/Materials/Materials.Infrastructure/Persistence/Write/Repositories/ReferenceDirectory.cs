using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class ReferenceDirectory(MaterialsWriteDbContext db) : IReferenceDirectory
{
    public Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct) => db.Languages.AnyAsync(l => l.Code == code, ct);

    public async Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct)
        => (await db.Experiences.Where(e => codes.Contains(e.Code)).Select(e => e.Code).ToListAsync(ct)).ToHashSet();

    public Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        var keys = Keys(codes);
        return Existing(db.Tags.Where(t => t.Language == language && keys.Contains(t.Code)).Select(t => t.Code), ct);
    }

    public Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        var keys = Keys(codes);
        return Existing(db.People.Where(p => p.Language == language && keys.Contains(p.Code)).Select(p => p.Code), ct);
    }

    public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
    {
        var keys = Keys(codes);
        return Existing(db.Terms.Where(t => !t.IsDeleted && t.Language == language && keys.Contains(t.Code)).Select(t => t.Code), ct);
    }

    public async Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct)
    {
        var candidates = slugs.Select(Slug.FromTrusted).ToList();
        var found = await db.Contents.Where(c => !c.IsDeleted && candidates.Contains(c.Slug)).Select(c => c.Slug).ToListAsync(ct);
        return found.Select(s => s.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct)
    {
        var ids = contentIds.Select(ContentId.From).ToList();
        var found = await db.Contents.AsNoTracking().Where(c => !c.IsDeleted && ids.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
        return found.Select(id => id.Value).ToHashSet();
    }

    /// <summary>Kody do porównania w bazie; pusty kod nie może istnieć w słowniku.</summary>
    private static List<DictionaryCode> Keys(IReadOnlyCollection<string> codes)
        => [.. codes.Where(c => !string.IsNullOrEmpty(c)).Select(DictionaryCode.FromTrusted)];

    private static async Task<IReadOnlySet<string>> Existing(IQueryable<DictionaryCode> query, CancellationToken ct)
        => new HashSet<string>((await query.ToListAsync(ct)).Select(c => c.Value), StringComparer.OrdinalIgnoreCase);
}
