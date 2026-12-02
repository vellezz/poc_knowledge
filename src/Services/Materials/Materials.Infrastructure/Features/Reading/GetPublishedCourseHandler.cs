using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Szczegóły kursu widocznego dla czytelnika z modułami i lekcjami. Niewidoczna lekcja jest pomijana, kurs zostaje; moduł
/// bez widocznych lekcji też jest pomijany. Niewidoczny kurs to 404.
/// </summary>
internal sealed class GetPublishedCourseHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader contents)
    : IRequestHandler<GetPublishedCourse, Result<CourseDetail>>
{
    public async Task<Result<CourseDetail>> Handle(GetPublishedCourse query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var row = await db.VisibleCourseVersions(reader)
            .Join(db.Courses.Where(c => c.Slug == query.Slug), v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null) return Failure.NotFound($"Kurs '{query.Slug}' nie istnieje.");

        var visibleContentIds = db.VisibleContentIds(reader);
        var lessons = await (
                from m in db.CourseModules
                where m.CourseVersionId == row.VersionId
                join l in db.Lessons on m.Id equals l.CourseModuleId
                where visibleContentIds.Contains(l.ContentId)
                select new { l.CourseModuleId, ModuleOrder = m.Order, ModuleTitle = m.Title, l.Id, l.Order, l.ContentId })
            .ToListAsync(cancellationToken);
        var lessonContents = await contents.ByIdsAsync([.. lessons.Select(l => l.ContentId)], reader, cancellationToken);

        // Materiał wycofany między zapytaniami nie ma streszczenia: lekcja znika tak samo jak niewidoczna.
        var visibleLessons = lessons.Where(l => lessonContents.ContainsKey(l.ContentId)).ToList();
        var modules = visibleLessons
            .GroupBy(l => (l.CourseModuleId, l.ModuleOrder, l.ModuleTitle))
            .OrderBy(g => g.Key.ModuleOrder)
            .Select(g => new CourseModuleDto(g.Key.CourseModuleId, g.Key.ModuleTitle,
                [.. g.OrderBy(l => l.Order).Select(l => new CourseLessonDto(l.Id, lessonContents[l.ContentId]))]))
            .ToList();

        var tags = await ReaderTags.ForCourseVersionsAsync(db, [row.VersionId], reader.Language, cancellationToken);
        return new CourseDetail(row.ToSummary(tags.GetValueOrDefault(row.VersionId) ?? [], visibleLessons.Count), modules);
    }
}
