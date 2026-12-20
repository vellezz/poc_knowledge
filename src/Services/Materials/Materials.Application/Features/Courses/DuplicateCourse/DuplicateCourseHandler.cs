using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.Courses.DuplicateCourse;

internal sealed class DuplicateCourseHandler(
    ICourseRepository courses, ICourseVersionRepository versions, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<DuplicateCourseCommand, Result<DuplicatedCourse>>
{
    public async Task<Result<DuplicatedCourse>> Handle(DuplicateCourseCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var original = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        if (original is null) return EditorialVersionErrors.NotFound(command.VersionId);
        var course = await courses.GetAsync(original.CourseId, cancellationToken);
        if (course is null) return CourseErrors.NotFound(original.CourseId.Value);
        if (!course.Duplicate(original, editor, clock.GetUtcNow()).TryGetValue(out var duplicate, out var failure)) return failure;
        courses.Add(duplicate.Course);
        versions.Add(duplicate.Draft);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new DuplicatedCourse(duplicate.Course.Id.Value, duplicate.Draft.Id.Value);
    }
}
