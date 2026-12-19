using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.DiscardVersion;

public sealed record DiscardVersionCommand(Guid VersionId) : ICommand;
