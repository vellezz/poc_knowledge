using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Reading;

internal sealed class GetPublishedCourseHandler(MaterialsReadDbContext db, ReaderDictionary dictionary, ContentSummaryReader contents)
    : IRequestHandler<GetPublishedCourse, Result<ReadingCourseDetail>>
{
    public async Task<Result<ReadingCourseDetail>> Handle(GetPublishedCourse query, CancellationToken cancellationToken)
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

        var visibleLessons = lessons.Where(l => lessonContents.ContainsKey(l.ContentId)).ToList();
        var modules = visibleLessons
            .GroupBy(l => (l.CourseModuleId, l.ModuleOrder, l.ModuleTitle))
            .OrderBy(g => g.Key.ModuleOrder)
            .Select(g => new ReadingCourseModuleDto(g.Key.CourseModuleId, g.Key.ModuleTitle,
                [.. g.OrderBy(l => l.Order).Select(l => new CourseLessonDto(l.Id, lessonContents[l.ContentId]))]))
            .ToList();

        var tags = await ReaderTags.ForCourseVersionsAsync(db, [row.VersionId], reader.Language, cancellationToken);
        return new ReadingCourseDetail(row.ToSummary(tags.GetValueOrDefault(row.VersionId) ?? [], visibleLessons.Count), modules);
    }
}
