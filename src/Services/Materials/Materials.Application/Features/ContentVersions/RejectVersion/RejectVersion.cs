using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

public sealed record RejectVersion(Guid VersionId, string? Comment) : ICommand;
