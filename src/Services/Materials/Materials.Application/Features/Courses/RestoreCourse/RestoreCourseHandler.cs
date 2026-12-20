using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;
using MediatR;

namespace Materials.Application.Features.Courses.RestoreCourse;

internal sealed class RestoreCourseHandler(ICourseRepository courses, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RestoreCourseCommand, Result>
{
    public async Task<Result> Handle(RestoreCourseCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var course = await courses.GetDeletedAsync(CourseId.From(command.CourseId), cancellationToken);
        if (course is null) return CourseErrors.NotInBin(command.CourseId);
        return course.Restore(editor, clock.GetUtcNow());
    }
}
