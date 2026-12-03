using Materials.Application.Editorial;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

public sealed record TransitionCourseVersionCommand(Guid VersionId, string? To, string? Comment) : TransitionCommand(VersionId, To, Comment);
