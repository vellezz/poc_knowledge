using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions;

internal sealed class ContentVersionReader(MaterialsReadDbContext db)
{
    public async Task<VersionDetail?> FindAsync(Guid versionId, CancellationToken ct)
    {
        var loaded = await LoadAsync(versionId, ct);
        if (loaded is null || !await ParentAliveAsync(loaded.Version.ContentId, ct)) return null;
        var isStale = await StaleCheck.IsStaleAsync(db, loaded.Version.ContentId, loaded.Version.SourceVersionId, ct);
        return VersionDetails.From(loaded, isStale);
    }

    private Task<ContentVersionWithChildren?> LoadAsync(Guid versionId, CancellationToken ct)
        => db.ContentVersions
            .Where(v => v.Id == versionId)
            .Select(v => new ContentVersionWithChildren(
                v,
                db.ContentVersionExperiences.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionTags.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionPeople.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionSources.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionFollowUps.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionReferences.Where(x => x.VersionId == v.Id).ToList(),
                db.ContentVersionMedia.Where(x => x.VersionId == v.Id).ToList()))
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    private Task<bool> ParentAliveAsync(Guid contentId, CancellationToken ct) => db.Contents.AnyAsync(c => c.Id == contentId, ct);
}
