using Materials.Application.Editorial;

namespace Materials.Application.Features.CourseVersions.TransitionCourseVersion;

public sealed record TransitionCourseVersionCommand(Guid VersionId, string? Action, string? Comment, DateTimeOffset? PublishAt = null)
    : TransitionCommand(VersionId, Action, Comment, PublishAt);
