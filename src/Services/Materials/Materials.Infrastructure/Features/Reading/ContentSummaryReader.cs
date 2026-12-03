using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.Codes;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class ContentSummaryReader(MaterialsDbContext db)
{
    public async Task<Page<ContentSummary>> PageAsync(
        IQueryable<ContentVersion> versions, ReaderPage page, ReaderContext reader, CancellationToken ct)
    {
        var rows = await ReaderListing.Ordered<ContentVersion, ContentVersionId>(versions, page, reader.Collation).Take(page.Paging.Limit + 1)
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        var shown = rows.Take(page.Paging.Limit).ToList();
        return new Page<ContentSummary>(
            await SummariesAsync(shown, reader.Language, ct),
            page.Paging.NextCursor(rows, r => new ListPosition(page.Sort, r.PublishedAt, r.Title, r.VersionId)));
    }

    public async Task<IReadOnlyDictionary<Guid, ContentSummary>> ByIdsAsync(
        IReadOnlyCollection<Guid> ids, ReaderContext reader, CancellationToken ct)
    {
        if (ids.Count == 0) return new Dictionary<Guid, ContentSummary>();
        var wanted = ids.Distinct().Select(ContentId.From).ToList();
        var rows = await db.VisibleContentVersions(reader)
            .Where(v => wanted.Contains(v.ContentId))
            .Join(db.Contents, v => v.ContentId, c => c.Id, SummaryProjection.Projection)
            .ToListAsync(ct);
        return (await SummariesAsync(rows, reader.Language, ct)).ToDictionary(s => s.Id);
    }

    public async Task<IReadOnlyList<ContentSummary>> SummariesAsync(IReadOnlyList<SummaryProjection> rows, LanguageCode language, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var tags = await ReaderTags.ForContentVersionsAsync(db, [.. rows.Select(r => r.VersionId)], language, ct);
        return [.. rows.Select(r => r.ToSummary(tags.GetValueOrDefault(r.VersionId) ?? []))];
    }
}
