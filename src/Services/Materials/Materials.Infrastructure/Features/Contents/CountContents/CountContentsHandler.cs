using Materials.Application.Features.Contents.CountContents;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents.CountContents;

internal sealed class CountContentsHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<CountContentsQuery, Result<ContentCounts>>
{
    public async Task<Result<ContentCounts>> Handle(CountContentsQuery query, CancellationToken cancellationToken)
    {
        var versions = db.ContentVersions.AsNoTracking();
        return new ContentCounts(
            await CountAsync(versions.Where(v => v.State == VersionState.InReview), cancellationToken),
            await CountAsync(versions.WhereStale(db), cancellationToken),
            await CountAsync(versions.WhereReviewOverdue(clock), cancellationToken));
    }

    private Task<int> CountAsync(IQueryable<ContentVersion> versions, CancellationToken ct)
        => db.Contents.CountAsync(c => versions.Any(v => v.ContentId == c.Id), ct);
}
