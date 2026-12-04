using System.Data.SqlTypes;
using Materials.Application.Common;
using Materials.Application.Features;
using Materials.Application.Features.ContentVersions.ListReviewDue;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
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
        var contents =
            from v in db.ContentVersions.AsNoTracking()
            join c in db.Contents on v.ContentId equals c.Id
            where v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.ContentId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        var courses =
            from v in db.CourseVersions.AsNoTracking()
            join c in db.Courses on v.CourseId equals c.Id
            where v.State == VersionState.Published && v.ReviewDueAt != null && v.ReviewDueAt <= until
            select new { v.CourseId, c.Slug, v.Id, v.Language, v.Title, ReviewDueAt = v.ReviewDueAt!.Value };
        if (page.After is { } after)
        {
            var lastDue = after.ReviewDueAt;
            var lastContent = ContentVersionId.From(after.VersionId);
            var lastCourse = CourseVersionId.From(after.VersionId);
            contents = contents.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && r.Id.CompareTo(lastContent) > 0));
            courses = courses.Where(r => r.ReviewDueAt > lastDue || (r.ReviewDueAt == lastDue && r.Id.CompareTo(lastCourse) > 0));
        }

        var dueContents = await contents.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        var dueCourses = await courses.OrderBy(r => r.ReviewDueAt).ThenBy(r => r.Id).Take(page.Limit + 1).ToListAsync(cancellationToken);
        // The cursor is compared by SQL Server, so the two lists are merged in its order of identifiers: SqlGuid compares the way the server does.
        var rows = dueContents
            .Select(r => new ReviewDueItem(EnumText.ToText(SubjectKind.Content), r.ContentId.Value, null, r.Slug.Value, r.Id.Value, r.Language.Value, r.Title, r.ReviewDueAt))
            .Concat(dueCourses.Select(r => new ReviewDueItem(
                EnumText.ToText(SubjectKind.Course), null, r.CourseId.Value, r.Slug.Value, r.Id.Value, r.Language.Value, r.Title, r.ReviewDueAt)))
            .OrderBy(r => r.ReviewDueAt).ThenBy(r => new SqlGuid(r.VersionId))
            .Take(page.Limit + 1).ToList();
        return new Page<ReviewDueItem>([.. rows.Take(page.Limit)], page.NextCursor(rows, r => new DueKey(r.ReviewDueAt, r.VersionId)));
    }
}
