using Materials.Application.Common;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.ListPublishedCourses;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading.ListPublishedCourses;

internal sealed class ListPublishedCoursesHandler(MaterialsDbContext db, ReaderDictionary dictionary, CourseSummaryReader summaries)
    : IRequestHandler<ListPublishedCoursesQuery, Result<Page<CourseSummary>>>
{
    public async Task<Result<Page<CourseSummary>>> Handle(ListPublishedCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var filter = query.Query;
        if (!QueryParameter.Optional(filter.Tag, "tag", DictionaryCode.Create).TryGetValue(out var tag, out var invalidTag)) return invalidTag;
        if (!ReaderListing.Parse(filter.Sort, filter.Cursor, filter.Limit).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var versions = db.VisibleCourseVersions(reader);
        if (tag is { } wantedTag) versions = versions.Where(v => v.Tags.Any(x => x.Code == wantedTag));
        if (filter.Level is { } level) versions = versions.Where(v => v.Level == level);
        if (filter.AgeBand is { } ageBand) versions = versions.Where(v => v.AgeBand == ageBand);

        var rows = await ReaderListing.Ordered<CourseVersion, CourseVersionId>(versions, page, reader.Collation).Take(page.Take + 1)
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Take).ToList();
        var next = rows.Count > page.Take
            ? ReaderListing.CursorAfter(page.Sort, shown[^1].PublishedAt, shown[^1].Title, shown[^1].VersionId)
            : null;
        return new Page<CourseSummary>(await summaries.SummariesAsync(reader, shown, cancellationToken), next);
    }
}
