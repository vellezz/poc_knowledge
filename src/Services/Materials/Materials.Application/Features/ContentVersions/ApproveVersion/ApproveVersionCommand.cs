using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

public sealed record ApproveVersionCommand(Guid VersionId, string? Comment) : ICommand;
