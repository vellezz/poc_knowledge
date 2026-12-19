using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.CourseVersions.DiscardCourseVersion;

public sealed record DiscardCourseVersionCommand(Guid VersionId) : ICommand;
