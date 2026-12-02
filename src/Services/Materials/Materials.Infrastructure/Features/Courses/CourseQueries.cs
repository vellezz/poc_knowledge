using Materials.Application.Common;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Features.Versions;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>Kursy w panelu: odczyt z listą wersji, lista stronicowana kursorem.</summary>
public sealed class CourseQueries(MaterialsReadDbContext db)
{
    public const int DefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int MaxQueryLength = 200;

    public async Task<Result<CourseDetail>> GetAsync(Guid courseId, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == courseId, ct);
        if (course is null)
        {
            return Failure.NotFound($"Kurs {courseId} nie istnieje.");
        }

        var versions = await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == courseId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .ToListAsync(ct);
        var facts = versions.Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange)).ToList();

        return new CourseDetail(
            course.Id, course.Slug, course.CreatedAt, course.UpdatedAt,
            [.. versions.Select(v => new CourseVersionSummary(
                v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId, StaleCheck.IsStale(v.SourceVersionId, facts)))]);
    }

    /// <summary>
    /// Lista od ostatnio zmienionych (<c>UpdatedAt</c> malejąco, remis po <c>Id</c>). Filtry: stan i język
    /// (kurs ma wersję spełniającą oba), <paramref name="q"/> w slugu albo w tytule którejkolwiek wersji.
    /// </summary>
    public async Task<Result<Page<CourseListItem>>> ListAsync(
        string? state, string? language, string? q, string? cursor, int? limit, CancellationToken ct)
    {
        var parsed = AdminListing.Parse(state, language, q, cursor, limit);
        if (!parsed.IsSuccess)
        {
            return parsed.Failure!;
        }

        var filter = parsed.Value;
        var query = db.Courses.AsNoTracking();
        if (filter.State is not null || filter.Language is not null)
        {
            query = query.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (filter.State == null || v.State == filter.State) && (filter.Language == null || v.Language == filter.Language)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            query = query.Where(c => c.Slug.Contains(filter.Q) || db.CourseVersions.Any(v => v.CourseId == c.Id && v.Title.Contains(filter.Q)));
        }

        var (page, next) = await AdminListing.PageAsync(AdminListing.Ordered(query, filter), filter.Take, ct);
        var ids = page.Select(c => c.Id).ToList();
        var versions = (await db.CourseVersions.AsNoTracking()
                .Where(v => ids.Contains(v.CourseId))
                .Select(v => new { v.CourseId, v.Id, v.Language, v.VersionNo, v.State, v.Title })
                .ToListAsync(ct))
            .ToLookup(v => v.CourseId);

        var items = page.Select(c => new CourseListItem(
            c.Id, c.Slug, c.CreatedAt, c.UpdatedAt,
            [.. versions[c.Id].OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
                .Select(v => new CourseListVersion(v.Id, v.Language, v.VersionNo, EnumText.ToText(v.State), v.Title))])).ToList();
        return new Page<CourseListItem>(items, next);
    }
}
