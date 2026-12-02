using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SaveCourseVersion(Guid VersionId, byte[] RowVersion, SaveCourseVersionCommand Command) : ICommand;
