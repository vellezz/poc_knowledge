using Materials.Application.Editorial;

namespace Materials.Application.Features.ContentVersions.TransitionVersion;

public sealed record TransitionVersionCommand(Guid VersionId, string? To, string? Comment) : TransitionCommand(VersionId, To, Comment);
