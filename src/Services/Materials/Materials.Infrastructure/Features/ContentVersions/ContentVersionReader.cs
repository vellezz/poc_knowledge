using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions;

internal sealed class ContentVersionReader(MaterialsDbContext db)
{
    public async Task<VersionDetail?> FindAsync(Guid versionId, CancellationToken ct)
    {
        var id = ContentVersionId.From(versionId);
        var version = await db.ContentVersions.AsNoTracking()
            .Include(v => v.Experiences).Include(v => v.Tags).Include(v => v.People).Include(v => v.Sources)
            .Include(v => v.FollowUps).Include(v => v.References).Include(v => v.Media)
            .AsSplitQuery()
            .SingleOrDefaultAsync(v => v.Id == id, ct);
        if (version is null || !await db.Contents.AnyAsync(c => c.Id == version.ContentId && !c.IsDeleted, ct)) return null;

        var isStale = await StaleCheck.IsStaleAsync(db, version.ContentId, version.SourceVersionId?.Value, ct);
        return VersionDetails.From(version, isStale);
    }
}
