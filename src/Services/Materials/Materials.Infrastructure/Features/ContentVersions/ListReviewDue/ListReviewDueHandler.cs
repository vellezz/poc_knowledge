using Materials.Application.Common;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.ContentVersions.ListReviewDue;

internal sealed class ListReviewDueHandler(MaterialsDbContext db, TimeProvider clock) : IRequestHandler<ListReviewDueQuery, Result<Page<ReviewDueItem>>>
{
    private sealed record DueKey(DateOnly ReviewDueAt, Guid VersionId);

    public async Task<Result<Page<ReviewDueItem>>> Handle(ListReviewDueQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalDate(query.Before, "before").TryGetValue(out var before, out var invalidBefore)) return invalidBefore;
        if (!PageRequest<DueKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;
        var until = before ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var due =
            from v in db.ContentVersions.AsNoTracking()
            join c in db.Contents on v.ContentId equals c.Id
            where v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.ContentId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        if (page.After is { } after)
        {
            var lastDue = after.ReviewDueAt;
            var lastId = ContentVersionId.From(after.VersionId);
            due = due.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && r.Id.CompareTo(lastId) > 0));
        }

        var rows = await due.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        return new Page<ReviewDueItem>(
            [.. rows.Take(page.Limit).Select(r => new ReviewDueItem(r.ContentId.Value, r.Slug.Value, r.Id.Value, r.Language.Value, r.Title, r.ReviewDueAt))],
            page.NextCursor(rows, r => new DueKey(r.ReviewDueAt, r.Id.Value)));
    }
}
