using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using MediatR;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

internal sealed class SaveCourseVersionHandler(
    ICourseVersionRepository versions, ICourseRepository courses, IReferenceDirectory directory, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveCourseVersionCommand, Result<SavedCourseVersion>>
{
    public async Task<Result<SavedCourseVersion>> Handle(SaveCourseVersionCommand command, CancellationToken cancellationToken)
    {
        if (!command.Input.ToRevision().TryGetValue(out var revision, out var invalid)) return invalid;
        var version = await versions.GetForRevisionAsync(CourseVersionId.From(command.VersionId), cancellationToken);
        if (version is null) return CourseVersionErrors.NotFound(command.VersionId);
        var course = await courses.GetAsync(version.CourseId, cancellationToken);
        if (course is null) return CourseVersionErrors.NotFound(command.VersionId);
        if (version.RowVersion != command.RowVersion) return PersistenceConflicts.ConcurrencyConflict;
        var unknownCodes = await new CourseReferenceChecks(directory).FindUnknownAsync(version.Language, command.Input, cancellationToken);
        var revised = version.Revise(course, user.AsEditor(), revision, unknownCodes, clock.GetUtcNow());
        if (revised.TryGetFailure(out var failure)) return failure;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new SavedCourseVersion(WrittenCourseVersion.From(version), await versions.IsStaleAsync(version, cancellationToken));
    }
}
