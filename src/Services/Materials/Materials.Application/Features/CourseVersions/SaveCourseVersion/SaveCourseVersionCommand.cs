using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SaveCourseVersionCommand(Guid VersionId, byte[] RowVersion, SaveCourseVersionInput Input) : ICommand;
