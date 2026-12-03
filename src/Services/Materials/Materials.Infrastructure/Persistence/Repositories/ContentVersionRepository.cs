using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Features.Common;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class ContentVersionRepository(MaterialsDbContext db) : IContentVersionRepository
{
    public Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct) => WithCollections().SingleOrDefaultAsync(v => v.Id == id, ct);

    public async Task<ContentVersion?> GetForRevisionAsync(ContentVersionId id, byte[] expectedRowVersion, CancellationToken ct)
    {
        var version = await GetAsync(id, ct);
        if (version is null) return null;
        var entry = db.Entry(version);
        // The row is written even when only its child rows change, so every revision is checked against If-Match and gets a new row version.
        entry.State = EntityState.Modified;
        entry.Property(v => v.RowVersion).OriginalValue = expectedRowVersion;
        return version;
    }

    public Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
        => WithCollections().SingleOrDefaultAsync(v => v.ContentId == contentId && v.Language == language && v.State == VersionState.Published, ct);

    public async Task<IReadOnlyList<ContentVersion>> ListPublishedAsync(ContentId contentId, CancellationToken ct)
        => await db.ContentVersions.Where(v => v.ContentId == contentId && v.State == VersionState.Published).ToListAsync(ct);

    public async Task<VersionLine> GetLineAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
    {
        var openStates = EditorialVersion<ContentVersionId>.OpenStates;
        var line = await db.ContentVersions.AsNoTracking().Where(v => v.ContentId == contentId && v.Language == language)
            .Select(v => new { v.VersionNo, IsOpen = openStates.Contains(v.State) }).ToListAsync(ct);
        return new VersionLine(line.Count == 0 ? null : VersionNo.FromTrusted(line.Max(v => v.VersionNo.Value)), line.Any(v => v.IsOpen));
    }

    public async Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct)
    {
        var ids = contentIds.Select(ContentId.From).ToList();
        var published = await db.ContentVersions.AsNoTracking()
            .Where(v => ids.Contains(v.ContentId) && v.Language == language && v.State == VersionState.Published)
            .Select(v => v.ContentId).Distinct().ToListAsync(ct);
        return published.Select(id => id.Value).ToHashSet();
    }

    public Task<bool> IsStaleAsync(ContentVersion version, CancellationToken ct)
        => StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId?.Value, ct);

    public void Add(ContentVersion version) => db.ContentVersions.Add(version);

    private IQueryable<ContentVersion> WithCollections()
        => db.ContentVersions
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery();
}
