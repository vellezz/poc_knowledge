using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

public sealed record RejectVersionCommand(Guid VersionId, string? Comment) : ICommand;
