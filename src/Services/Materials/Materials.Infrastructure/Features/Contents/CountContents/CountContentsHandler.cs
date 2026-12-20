using Materials.Application.Features.Contents.CountContents;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents.CountContents;

internal sealed class CountContentsHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<CountContentsQuery, Result<ContentCounts>>
{
    public async Task<Result<ContentCounts>> Handle(CountContentsQuery query, CancellationToken cancellationToken)
    {
        if (!ContentCriteria.Create(query.Language, query.Type, query.Experience, query.Tag, query.Stale, query.ReviewOverdue, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;

        Task<int> In(VersionState state) => criteria.Matching(db, clock, state, null).CountAsync(cancellationToken);
        return new ContentCounts(
            await In(VersionState.InReview),
            await (criteria with { Stale = true }).Matching(db, clock, null, null).CountAsync(cancellationToken),
            await (criteria with { ReviewOverdue = true }).Matching(db, clock, null, null).CountAsync(cancellationToken),
            await criteria.Matching(db, clock, null, null).CountAsync(cancellationToken),
            await criteria.Matching(db, clock, null, true).CountAsync(cancellationToken),
            await In(VersionState.Draft),
            await In(VersionState.Approved),
            await In(VersionState.Published),
            await In(VersionState.Withdrawn));
    }
}
