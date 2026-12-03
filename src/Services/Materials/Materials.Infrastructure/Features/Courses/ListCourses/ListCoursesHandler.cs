using Materials.Application.Common;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses.ListCourses;

internal sealed class ListCoursesHandler(MaterialsDbContext db) : IRequestHandler<ListCoursesQuery, Result<Page<CourseListItem>>>
{
    public async Task<Result<Page<CourseListItem>>> Handle(ListCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!QueryParameter.OptionalEnum<VersionState>(query.State, "state").TryGetValue(out var state, out var invalidState)) return invalidState;
        if (!QueryParameter.Optional(query.Language, "language", LanguageCode.Create).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.OptionalText(query.Q, "q").TryGetValue(out var q, out var invalidQ)) return invalidQ;
        if (!PageRequest<UpdatedKey>.Create(query.Limit, query.Cursor).TryGetValue(out var page, out var invalidPage)) return invalidPage;

        var courses = db.Courses.AsNoTracking();
        if (state is not null || language is not null)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (state == null || v.State == state) && (language == null || v.Language == language)));
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            courses = courses.Where(c => ((string)c.Slug).Contains(q) || db.CourseVersions.Any(v => v.CourseId == c.Id && v.Title.Contains(q)));
        }

        if (page.After is { } after)
        {
            var lastUpdatedAt = after.UpdatedAt;
            var lastId = CourseId.From(after.Id);
            courses = courses.Where(c => c.UpdatedAt < lastUpdatedAt || (c.UpdatedAt == lastUpdatedAt && c.Id.CompareTo(lastId) > 0));
        }

        var rows = await courses.OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id).Take(page.Limit + 1)
            .Select(c => new { c.Id, c.Slug, c.CreatedAt, c.UpdatedAt })
            .ToListAsync(cancellationToken);
        var shown = rows.Take(page.Limit).ToList();
        var ids = shown.Select(c => c.Id).ToList();
        var versions = (await db.CourseVersions.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(cancellationToken))
            .ToLookup(v => v.CourseId);
        return new Page<CourseListItem>(
            [.. shown.Select(c => new CourseListItem(
                c.Id.Value, c.Slug.Value, c.CreatedAt, c.UpdatedAt,
                [.. versions[c.Id].OrderBy(v => v.Language.Value, StringComparer.Ordinal).ThenByDescending(v => v.VersionNo.Value)
                    .Select(v => new CourseListVersion(v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title))]))],
            page.NextCursor(rows, c => new UpdatedKey(c.UpdatedAt, c.Id.Value)));
    }
}
