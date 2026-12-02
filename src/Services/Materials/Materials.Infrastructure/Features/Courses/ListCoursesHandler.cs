using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>
/// Kursy w panelu od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>), stronicowane kursorem.
/// Filtry: stan i język (kurs ma wersję spełniającą oba), <c>q</c> w slugu albo w tytule którejkolwiek wersji.
/// </summary>
internal sealed class ListCoursesHandler(MaterialsReadDbContext db) : IRequestHandler<ListCourses, Result<Page<CourseListItem>>>
{
    public async Task<Result<Page<CourseListItem>>> Handle(ListCourses query, CancellationToken cancellationToken)
    {
        if (!AdminListing.Parse(query.State, query.Language, query.Q, query.Cursor, query.Limit).TryGetValue(out var filter, out var invalidFilter)) return invalidFilter;
        var courses = db.Courses.AsNoTracking();
        if (filter.State is not null || filter.Language is not null)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == LanguageFilter.Parse(filter.Language))));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            courses = courses.Where(c => c.Slug.Contains(filter.Q) || db.CourseVersions.Any(v => v.CourseId == c.Id && v.Title.Contains(filter.Q)));
        }

        var (page, next) = await AdminListing.PageAsync(AdminListing.Ordered(courses, filter), filter.Take, cancellationToken);
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.CourseVersions.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.CourseId);
        return new Page<CourseListItem>(
            [.. page.Select(c => new CourseListItem(
                c.Id, c.Slug, c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo)
                    .Select(v => new CourseListVersion(v.Id, v.Language.Value, v.VersionNo, EnumText.ToText(v.State), v.Title))]))],
            next);
    }
}
