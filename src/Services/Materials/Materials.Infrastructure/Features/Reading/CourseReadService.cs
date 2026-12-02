using System.Linq.Expressions;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Application.Features.Reading.ListPublishedCourses;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Domain.BuildingBlocks;
using Materials.Application.Paging;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Kursy dla czytelnika. Kurs jest widoczny wg <see cref="Visibility.VisibleCourseVersions"/>; jego lekcje — wg widoczności
/// materiału (niewidoczna lekcja jest pomijana, kurs zostaje; moduł bez widocznych lekcji też jest pomijany).
/// </summary>
public sealed class CourseReadService(MaterialsReadDbContext db, ContentReadService contents, ReaderDictionary dictionary)
{
    public async Task<Result<Page<CourseSummary>>> ListAsync(ReaderContext reader, CourseListQuery query, CancellationToken ct)
    {
        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var page = ReaderListing.Parse(query.Sort, query.Cursor, query.Limit);
        if (!page.IsSuccess)
        {
            return page.Failure!;
        }

        var versions = db.VisibleCourseVersions(reader);
        if (query.Tag is { } tag)
        {
            versions = versions.Where(v => db.CourseVersionTags.Any(x => x.VersionId == v.Id && x.TagCode == tag));
        }

        if (query.Level is { } level)
        {
            versions = versions.Where(v => v.Level == level);
        }

        if (query.AgeBand is { } ageBand)
        {
            versions = versions.Where(v => v.AgeBand == ageBand);
        }

        var titleKeys = page.Value.Sort == ReaderSort.Title
            ? ReaderListing.TitleKeys(db, TitleSource.CourseVersions, language.Value.Collation)
            : null;
        var take = page.Value.Take;
        var rows = await ReaderListing.Ordered(versions, page.Value, titleKeys).Take(take + 1)
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .ToListAsync(ct);
        var shown = rows.Take(take).ToList();
        var summaries = await SummariesAsync(reader, shown, ct);
        var next = rows.Count > take
            ? ReaderListing.CursorAfter(page.Value.Sort, shown[^1].PublishedAt, shown[^1].Title, shown[^1].VersionId)
            : null;
        return new Page<CourseSummary>(summaries, next);
    }

    public async Task<Result<CourseDetail>> GetAsync(ReaderContext reader, string slug, CancellationToken ct)
    {
        var language = await dictionary.FindLanguageAsync(reader.Language, ct);
        if (!language.IsSuccess)
        {
            return language.Failure!;
        }

        var row = await db.VisibleCourseVersions(reader)
            .Join(db.Courses.Where(c => c.Slug == slug), v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .SingleOrDefaultAsync(ct);
        if (row is null)
        {
            return Failure.NotFound($"Kurs '{slug}' nie istnieje.");
        }

        var visibleContentIds = db.VisibleContentIds(reader);
        var lessons = await (
                from m in db.CourseModules
                where m.CourseVersionId == row.VersionId
                join l in db.Lessons on m.Id equals l.CourseModuleId
                where visibleContentIds.Contains(l.ContentId)
                select new { l.CourseModuleId, ModuleOrder = m.Order, ModuleTitle = m.Title, l.Id, l.Order, l.ContentId })
            .ToListAsync(ct);
        var lessonContents = await contents.GetSummariesByIdsAsync([.. lessons.Select(l => l.ContentId)], reader.Experience, reader.Language, ct);

        // Materiał wycofany między zapytaniami nie ma streszczenia: lekcja znika tak samo jak niewidoczna.
        var visibleLessons = lessons.Where(l => lessonContents.ContainsKey(l.ContentId)).ToList();
        var modules = visibleLessons
            .GroupBy(l => (l.CourseModuleId, l.ModuleOrder, l.ModuleTitle))
            .OrderBy(g => g.Key.ModuleOrder)
            .Select(g => new CourseModuleDto(g.Key.CourseModuleId, g.Key.ModuleTitle,
                [.. g.OrderBy(l => l.Order).Select(l => new CourseLessonDto(l.Id, lessonContents[l.ContentId]))]))
            .ToList();

        var tags = await ReaderTags.ForCourseVersionsAsync(db, [row.VersionId], reader.Language, ct);
        return new CourseDetail(row.ToSummary(tags.GetValueOrDefault(row.VersionId) ?? [], visibleLessons.Count), modules);
    }

    /// <summary>
    /// Streszczenia widocznych kursów o podanych identyfikatorach (odpowiednik
    /// <see cref="ContentReadService.GetSummariesByIdsAsync"/> dla innych modułów, np. aktywności). Niewidoczne i nieznane
    /// są pomijane; nieznany język daje pusty wynik.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, CourseSummary>> GetSummariesByIdsAsync(
        IReadOnlyCollection<Guid> courseIds, string experience, string language, CancellationToken ct)
    {
        if (courseIds.Count == 0)
        {
            return new Dictionary<Guid, CourseSummary>();
        }

        var reader = new ReaderContext(experience, language, null);
        var wanted = courseIds.Distinct().ToList();
        var rows = await db.VisibleCourseVersions(reader)
            .Where(v => wanted.Contains(v.CourseId))
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .ToListAsync(ct);
        return (await SummariesAsync(reader, rows, ct)).ToDictionary(s => s.Id);
    }

    /// <summary>
    /// Lekcje podanych wersji kursów (w dowolnym stanie) w kolejności modułów i lekcji, bez sprawdzania widoczności —
    /// wywołujący filtruje materiały przez <see cref="ContentReadService.GetSummariesByIdsAsync"/>. Jedno zapytanie.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LessonRef>>> GetLessonsByVersionIdsAsync(
        IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        if (courseVersionIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<LessonRef>>();
        }

        var wanted = courseVersionIds.Distinct().ToList();
        var lessons = await (
                from m in db.CourseModules
                where wanted.Contains(m.CourseVersionId)
                join l in db.Lessons on m.Id equals l.CourseModuleId
                select new { m.CourseVersionId, ModuleOrder = m.Order, l.Order, l.Id, l.ContentId })
            .ToListAsync(ct);
        return lessons
            .GroupBy(l => l.CourseVersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<LessonRef>)[.. g.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonRef(l.Id, l.ContentId))]);
    }

    /// <summary>Streszczenia kursów strony: tagi i liczba widocznych lekcji — po jednym zapytaniu dla całej strony.</summary>
    private async Task<IReadOnlyList<CourseSummary>> SummariesAsync(ReaderContext reader, IReadOnlyList<CourseSummaryProjection> rows, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var versionIds = rows.Select(r => r.VersionId).ToList();
        var tags = await ReaderTags.ForCourseVersionsAsync(db, versionIds, reader.Language, ct);
        var visibleContentIds = db.VisibleContentIds(reader);
        var counts = await (
                from m in db.CourseModules
                where versionIds.Contains(m.CourseVersionId)
                join l in db.Lessons on m.Id equals l.CourseModuleId
                where visibleContentIds.Contains(l.ContentId)
                group l by m.CourseVersionId into g
                select new { VersionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.VersionId, x => x.Count, ct);
        return [.. rows.Select(r => r.ToSummary(tags.GetValueOrDefault(r.VersionId) ?? [], counts.GetValueOrDefault(r.VersionId)))];
    }

    private sealed record CourseSummaryProjection(
        Guid CourseId, string Slug, Guid VersionId, string Language, string Title, string? Summary, int? DurationSec,
        string? Level, string? AgeBand, DateTimeOffset PublishedAt)
    {
        /// <summary>Wynik złączenia wersji z jej kursem (<c>CourseId</c> = <c>Id</c>).</summary>
        public static readonly Expression<Func<CourseVersionRow, CourseRow, CourseSummaryProjection>> Projection = (v, c) => new CourseSummaryProjection(
            v.CourseId, c.Slug, v.Id, v.Language, v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.PublishedAt!.Value);

        public CourseSummary ToSummary(IReadOnlyList<TagDto> tags, int lessonCount) => new(
            CourseId, Slug, VersionId, Language, Title, Summary, DurationSec, Level, AgeBand, tags, PublishedAt, lessonCount);
    }
}
