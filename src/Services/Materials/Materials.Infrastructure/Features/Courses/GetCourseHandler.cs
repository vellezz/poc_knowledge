using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence.Read;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>Kurs w panelu z listą wersji (od języka, potem od najnowszej) i nieaktualnością tłumaczeń.</summary>
internal sealed class GetCourseHandler(MaterialsReadDbContext db) : IRequestHandler<GetCourse, Result<CourseDetail>>
{
    public async Task<Result<CourseDetail>> Handle(GetCourse query, CancellationToken cancellationToken)
    {
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == query.CourseId, cancellationToken);
        if (course is null) return Failure.NotFound($"Kurs {query.CourseId} nie istnieje.");
        var versions = await db.CourseVersions.AsNoTracking()
            .Where(v => v.CourseId == query.CourseId)
            .OrderBy(v => v.Language).ThenByDescending(v => v.VersionNo)
            .ToListAsync(cancellationToken);
        var facts = versions.Select(v => new VersionFacts(v.Id, v.Language, v.VersionNo, v.State, v.IsMajorChange)).ToList();
        return new CourseDetail(
            course.Id, course.Slug, course.CreatedAt, course.UpdatedAt,
            [.. versions.Select(v => new CourseVersionSummary(
                v.Id, v.Language.Value, v.VersionNo, EnumText.ToText(v.State), v.Title, v.IsMajorChange, v.PublishedAt, v.ReviewDueAt,
                v.SourceVersionId, StaleCheck.IsStale(v.SourceVersionId, facts)))]);
    }
}
