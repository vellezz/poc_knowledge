using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using GetCourseQuery = Materials.Application.Features.Courses.GetCourse.GetCourse;

namespace Materials.Infrastructure.Features.Courses.GetCourse;

internal sealed class GetCourseHandler(MaterialsDbContext db) : IRequestHandler<GetCourseQuery, Result<CoursesCourseDetail>>
{
    public async Task<Result<CoursesCourseDetail>> Handle(GetCourseQuery query, CancellationToken cancellationToken)
    {
        var courseId = CourseId.From(query.CourseId);
        var course = await db.Courses.AsNoTracking()
            .Where(c => c.Id == courseId && !c.IsDeleted)
            .Select(c => new { c.Slug, c.CreatedAt, c.UpdatedAt })
            .SingleOrDefaultAsync(cancellationToken);
        if (course is null) return Failure.NotFound($"Kurs {query.CourseId} nie istnieje.");

        var versions = await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == courseId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .Select(v => new { v.Id, v.Language, v.VersionNo, v.State, v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt, v.SourceVersionId })
            .ToListAsync(cancellationToken);
        var facts = versions.Select(v => new VersionFacts(v.Id.Value, v.Language, v.VersionNo.Value, v.State, v.IsMajorChange)).ToList();
        return new CoursesCourseDetail(
            query.CourseId, course.Slug.Value, course.CreatedAt, course.UpdatedAt,
            [.. versions.Select(v => new CourseVersionSummary(
                v.Id.Value, v.Language.Value, v.VersionNo.Value, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId?.Value, StaleCheck.IsStale(v.SourceVersionId?.Value, facts)))]);
    }
}
