using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ListCoursesQuery = Materials.Application.Features.Courses.ListCourses.ListCourses;

namespace Materials.Infrastructure.Features.Courses.ListCourses;

internal sealed class ListCoursesHandler(MaterialsDbContext db) : IRequestHandler<ListCoursesQuery, Result<Page<CourseListItem>>>
{
    public async Task<Result<Page<CourseListItem>>> Handle(ListCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!AdminListing.Parse(query.State, query.Language, query.Q, query.Cursor, query.Limit).TryGetValue(out var filter, out var invalidFilter)) return invalidFilter;

        var courses = db.Courses.AsNoTracking().Where(c => !c.IsDeleted);
        if (filter.State is not null || filter.Language is not null)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == LanguageFilter.Parse(filter.Language))));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            courses = courses.Where(c => ((string)(object)c.Slug).Contains(filter.Q) || db.CourseVersions.Any(v => v.CourseId == c.Id && v.Title.Contains(filter.Q)));
        }

        if (filter.LastUpdatedAt is { } lastUpdatedAt)
        {
            courses = courses.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && ((Guid)(object)c.Id).CompareTo(filter.LastId) > 0));
        }

        var rows = await courses.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(filter.Take + 1)
            .Select(c => new { c.Id, c.Slug, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var page = rows.Take(filter.Take).ToList();
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.CourseVersions.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.CourseId);
        return new Page<CourseListItem>(
            [.. page.Select(c => new CourseListItem(
                c.Id.Value, c.Slug.Value, c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new CourseListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title))]))],
            rows.Count > filter.Take ? AdminListing.CursorAfter(page[^1].UpdatedAt, page[^1].Id.Value) : null);
    }
}
