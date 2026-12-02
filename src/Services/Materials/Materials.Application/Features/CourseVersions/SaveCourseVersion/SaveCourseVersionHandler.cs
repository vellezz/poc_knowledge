using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using MediatR;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal sealed class SaveCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IReferenceDirectory directory, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SaveCourseVersionCommand, Result>
{
    public async Task<Result> Handle(SaveCourseVersionCommand command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        var course = version is null ? null : await courses.GetAsync(version.CourseId, cancellationToken);
        if (version is null || course is null) return CourseVersionErrors.NotFound(command.VersionId);
        var unknownCodes = await new CourseReferenceChecks(directory).FindUnknownAsync(version.Language, command.Input, cancellationToken);
        return version.Revise(course, user.AsEditor(), command.RowVersion, command.Input.ToRevision(), unknownCodes, clock.GetUtcNow());
    }
}
