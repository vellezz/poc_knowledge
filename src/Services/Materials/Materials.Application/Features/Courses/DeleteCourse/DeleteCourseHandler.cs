using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.Courses.DeleteCourse;

/// <summary>
/// Wczytuje żywy kurs i jego opublikowane wersje i woła <see cref="Course.Delete"/> — udokumentowany przypadek użycia
/// zmieniający kilka agregatów: opublikowane wersje schodzą razem z kursem w tej samej transakcji.
/// </summary>
internal sealed class DeleteCourseHandler(ICourseRepository courses, ICourseVersionRepository versions, ICurrentUser user, IClock clock)
    : ICommandHandler<DeleteCourse>
{
    public async Task<Result> Handle(DeleteCourse command, CancellationToken cancellationToken)
    {
        var courseId = CourseId.From(command.CourseId);
        var course = await courses.GetAsync(courseId, cancellationToken);
        if (course is null) return CourseErrors.NotFound(command.CourseId);
        var publishedVersions = await versions.ListPublishedAsync(courseId, cancellationToken);
        return course.Delete(user.AsEditor(), publishedVersions, clock.UtcNow);
    }
}
