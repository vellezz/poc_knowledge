using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence;

internal sealed class ReferenceDirectory(CatalogWriteDbContext db) : IReferenceDirectory
{
    public async Task<LanguageCode?> FindLanguageAsync(string code, CancellationToken ct)
    {
        var found = await db.Languages.Where(l => l.Code == code).Select(l => l.Code).SingleOrDefaultAsync(ct);
        return found is null ? null : LanguageCode.FromTrusted(found);
    }

    public Task<IReadOnlySet<string>> ExistingExperiencesAsync(IReadOnlyCollection<string> codes, CancellationToken ct)
        => Existing(db.Experiences.Where(e => codes.Contains(e.Code)).Select(e => e.Code), ct);

    public Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
        => Existing(db.Tags.Where(t => t.Language == language.Value && codes.Contains(t.Code)).Select(t => t.Code), ct);

    public Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
        => Existing(db.People.Where(p => p.Language == language.Value && codes.Contains(p.Code)).Select(p => p.Code), ct);

    public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct)
        => Existing(db.Terms.Where(t => t.Language == language.Value && codes.Contains(t.Code)).Select(t => t.Code), ct);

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

    private static async Task<IReadOnlySet<string>> Existing(IQueryable<string> query, CancellationToken ct)
        => new HashSet<string>(await query.ToListAsync(ct), StringComparer.OrdinalIgnoreCase);
}
