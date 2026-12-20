using Materials.Infrastructure.Search.Editorial;
using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Contents.CountContents;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents.CountContents;

internal sealed class CountContentsHandler(MaterialsDbContext db, TimeProvider clock, ICurrentUser user, EditorialSearch search) : IRequestHandler<CountContentsQuery, Result<ContentCounts>>
{
    public async Task<Result<ContentCounts>> Handle(CountContentsQuery query, CancellationToken cancellationToken)
    {
        if (!ContentCriteria.Create(query.Language, query.Type, query.Experience, query.Tag, query.Stale, query.ReviewOverdue, query.Q).TryGetValue(out var criteria, out var invalid)) return invalid;
        if (query.Mine is true) criteria = criteria with { Editor = user.Subject };
        criteria = criteria with { Text = await search.MatchAsync(SubjectKind.Content, criteria.Q, cancellationToken) };

        IQueryable<Content> In(VersionState state) => criteria.Matching(db, clock, state, null);
        var (inReview, draft, approved, published, withdrawn) = (In(VersionState.InReview), In(VersionState.Draft), In(VersionState.Approved), In(VersionState.Published), In(VersionState.Withdrawn));
        var stale = (criteria with { Stale = true }).Matching(db, clock, null, null);
        var overdue = (criteria with { ReviewOverdue = true }).Matching(db, clock, null, null);
        var all = criteria.Matching(db, clock, null, null);
        var todo = criteria.Matching(db, clock, null, true);

        // All the numbers in one question to the database. Without a single material there is no row to hang them on, and they are all zero.
        var counts = await db.Contents.AsNoTracking().OrderBy(c => c.Id).Take(1)
            .Select(_ => new ContentCounts(inReview.Count(), stale.Count(), overdue.Count(), all.Count(), todo.Count(), draft.Count(), approved.Count(), published.Count(), withdrawn.Count()))
            .FirstOrDefaultAsync(cancellationToken);
        // The bin ignores the filter that hides what is deleted, and that holds for a whole question, so it is asked apart.
        var deleted = await (criteria with { Deleted = true }).Matching(db, clock, null, null).CountAsync(cancellationToken);
        return (counts ?? new ContentCounts(0, 0, 0, 0, 0, 0, 0, 0, 0)) with { Deleted = deleted };
    }
}
