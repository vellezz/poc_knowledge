using Materials.Application.Features.Reading;
using Materials.Infrastructure.Persistence.Read;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class CourseSummaryReader(MaterialsReadDbContext db)
{
    public async Task<IReadOnlyDictionary<Guid, CourseSummary>> ByIdsAsync(
        IReadOnlyCollection<Guid> courseIds, ReaderContext reader, CancellationToken ct)
    {
        if (courseIds.Count == 0) return new Dictionary<Guid, CourseSummary>();
        var wanted = courseIds.Distinct().ToList();
        var rows = await db.VisibleCourseVersions(reader)
            .Where(v => wanted.Contains(v.CourseId))
            .Join(db.Courses, v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .ToListAsync(ct);
        return (await SummariesAsync(reader, rows, ct)).ToDictionary(s => s.Id);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LessonRef>>> LessonsByVersionIdsAsync(
        IReadOnlyCollection<Guid> courseVersionIds, CancellationToken ct)
    {
        if (courseVersionIds.Count == 0) return new Dictionary<Guid, IReadOnlyList<LessonRef>>();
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

    public async Task<IReadOnlyList<CourseSummary>> SummariesAsync(ReaderContext reader, IReadOnlyList<CourseSummaryProjection> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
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
}
