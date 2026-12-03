using Materials.Application.Editorial;

namespace Materials.Application.Features.ContentVersions.TransitionVersion;

public sealed record TransitionVersionCommand(Guid VersionId, string? Action, string? Comment) : TransitionCommand(VersionId, Action, Comment);
