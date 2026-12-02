using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListPublishedCoursesQuery = Materials.Application.Features.Reading.ListPublishedCourses.ListPublishedCourses;

namespace Materials.Infrastructure.Features.Reading.ListPublishedCourses;

internal sealed class ListPublishedCoursesHandler(MaterialsDbContext db, ReaderDictionary dictionary, CourseSummaryReader summaries)
    : IRequestHandler<ListPublishedCoursesQuery, Result<Page<CourseSummary>>>
{
    public async Task<Result<Page<CourseSummary>>> Handle(ListPublishedCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var filter = query.Query;
        if (!ReaderListing.Parse(filter.Sort, filter.Cursor, filter.Limit).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var versions = db.VisibleCourseVersions(reader);
        if (filter.Tag is { } tag) versions = versions.Where(v => v.Tags.Any(x => x.Code == tag));
        if (filter.Level is { } level) versions = versions.Where(v => v.Level == level);
        if (filter.AgeBand is { } ageBand) versions = versions.Where(v => v.AgeBand == ageBand);

        var titleKeys = page.Sort == ReaderSort.Title ? ReaderListing.TitleKeys(db, TitleSource.CourseVersions, reader.Collation) : null;
        var rows = await ReaderListing.Ordered<CourseVersion, CourseVersionId>(versions, page, titleKeys).Take(page.Take + 1)
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Take).ToList();
        var next = rows.Count > page.Take
            ? ReaderListing.CursorAfter(page.Sort, shown[^1].PublishedAt, shown[^1].Title, shown[^1].VersionId)
            : null;
        return new Page<CourseSummary>(await summaries.SummariesAsync(reader, shown, cancellationToken), next);
    }
}
