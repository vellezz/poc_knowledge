using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

public sealed record TransitionCourseVersion(Guid VersionId, string? To, string? Comment) : ICommand;
