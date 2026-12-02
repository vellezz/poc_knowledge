using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>
/// Wczytuje wersję i jej żywy kurs, odszukuje experience, tagi i lekcje, których nie ma, i woła
/// <see cref="CourseVersion.Revise"/>.
/// </summary>
internal sealed class SaveCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IReferenceDirectory directory, ICurrentUser user, IClock clock)
    : ICommandHandler<SaveCourseVersion>
{
    public async Task<Result> Handle(SaveCourseVersion command, CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        var course = version is null ? null : await courses.GetAsync(version.CourseId, cancellationToken);
        if (version is null || course is null) return CourseVersionErrors.NotFound(command.VersionId);
        var unknownCodes = await new CourseReferenceChecks(directory).FindUnknownAsync(version.Language, command.Command, cancellationToken);
        return version.Revise(course, user.AsEditor(), command.RowVersion, command.Command.ToRevision(), unknownCodes, clock.UtcNow);
    }
}
