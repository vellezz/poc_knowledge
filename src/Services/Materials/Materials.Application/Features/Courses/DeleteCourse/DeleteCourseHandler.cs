using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using MediatR;

namespace Materials.Application.Features.Courses.DeleteCourse;

internal sealed class DeleteCourseHandler(ICourseRepository courses, ICourseVersionRepository versions, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<DeleteCourseCommand, Result>
{
    public async Task<Result> Handle(DeleteCourseCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var courseId = CourseId.From(command.CourseId);
        var course = await courses.GetAsync(courseId, cancellationToken);
        if (course is null) return CourseErrors.NotFound(command.CourseId);
        var publishedVersions = await versions.ListPublishedAsync(courseId, cancellationToken);
        return CourseLifecycle.Delete(course, publishedVersions, editor, clock.GetUtcNow());
    }
}
