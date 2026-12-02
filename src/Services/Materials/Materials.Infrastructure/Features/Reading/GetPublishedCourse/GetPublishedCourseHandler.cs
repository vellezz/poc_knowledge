using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetPublishedCourseQuery = Materials.Application.Features.Reading.GetPublishedCourse.GetPublishedCourse;

namespace Materials.Infrastructure.Features.Reading.GetPublishedCourse;

internal sealed class GetPublishedCourseHandler(MaterialsDbContext db, ReaderDictionary dictionary, ContentSummaryReader contents)
    : IRequestHandler<GetPublishedCourseQuery, Result<ReadingCourseDetail>>
{
    public async Task<Result<ReadingCourseDetail>> Handle(GetPublishedCourseQuery query, CancellationToken cancellationToken)
    {
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var slug = Slug.FromTrusted(query.Slug);
        var row = await db.VisibleCourseVersions(reader)
            .Join(db.Courses.Where(c => c.Slug == slug), v => v.CourseId, c => c.Id, CourseSummaryProjection.Projection)
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null) return Failure.NotFound($"Kurs '{query.Slug}' nie istnieje.");

        var versionId = CourseVersionId.From(row.VersionId);
        var visibleContentIds = db.VisibleContentIds(reader);
        var lessons = await (
                from v in db.CourseVersions.AsNoTracking()
                where v.Id == versionId
                from m in v.Modules
                from l in m.Lessons
                where visibleContentIds.Contains(l.ContentId)
                select new { ModuleId = m.Id.Value, ModuleOrder = m.Order, ModuleTitle = m.Title, LessonId = l.Id.Value, l.Order, ContentId = l.ContentId.Value })
            .ToListAsync(cancellationToken);
        var lessonContents = await contents.ByIdsAsync([.. lessons.Select(l => l.ContentId)], reader, cancellationToken);
        var visibleLessons = lessons.Where(l => lessonContents.ContainsKey(l.ContentId)).ToList();
        var modules = visibleLessons
            .GroupBy(l => (l.ModuleId, l.ModuleOrder, l.ModuleTitle))
            .OrderBy(g => g.Key.ModuleOrder)
            .Select(g => new ReadingCourseModuleDto(g.Key.ModuleId, g.Key.ModuleTitle,
                [.. g.OrderBy(l => l.Order).Select(l => new CourseLessonDto(l.LessonId, lessonContents[l.ContentId]))]))
            .ToList();
        var tags = await ReaderTags.ForCourseVersionsAsync(db, [row.VersionId], reader.Language, cancellationToken);
        return new ReadingCourseDetail(row.ToSummary(tags.GetValueOrDefault(row.VersionId) ?? [], visibleLessons.Count), modules);
    }
}
