using Materials.Application.Features.Reading;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class CourseSummaryReader(MaterialsDbContext db)
{
    public async Task<IReadOnlyDictionary<Guid, CourseSummary>> ByIdsAsync(
        IReadOnlyCollection<Guid> courseIds, ReaderContext reader, CancellationToken ct)
    {
        if (courseIds.Count == 0) return new Dictionary<Guid, CourseSummary>();
        var wanted = courseIds.Distinct().Select(CourseId.From).ToList();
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
        var wanted = courseVersionIds.Distinct().Select(CourseVersionId.From).ToList();
        var lessons = await (
                from v in db.CourseVersions.AsNoTracking()
                where wanted.Contains(v.Id)
                from m in v.Modules
                from l in m.Lessons
                select new { VersionId = v.Id.Value, ModuleOrder = m.Order, l.Order, LessonId = l.Id.Value, ContentId = l.ContentId.Value })
            .ToListAsync(ct);
        return lessons
            .GroupBy(l => l.VersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<LessonRef>)[.. g.OrderBy(l => l.ModuleOrder).ThenBy(l => l.Order).Select(l => new LessonRef(l.LessonId, l.ContentId))]);
    }

    public async Task<IReadOnlyList<CourseSummary>> SummariesAsync(ReaderContext reader, IReadOnlyList<CourseSummaryProjection> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var versionIds = rows.Select(r => r.VersionId).ToList();
        var wanted = versionIds.Select(CourseVersionId.From).ToList();
        var tags = await ReaderTags.ForCourseVersionsAsync(db, versionIds, reader.Language, ct);
        var visibleContentIds = db.VisibleContentIds(reader);
        var counts = await (
                from v in db.CourseVersions.AsNoTracking()
                where wanted.Contains(v.Id)
                from m in v.Modules
                from l in m.Lessons
                where visibleContentIds.Contains(l.ContentId)
                group l by v.Id into g
                select new { VersionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.VersionId.Value, x => x.Count, ct);
        return [.. rows.Select(r => r.ToSummary(tags.GetValueOrDefault(r.VersionId) ?? [], counts.GetValueOrDefault(r.VersionId)))];
    }
}
