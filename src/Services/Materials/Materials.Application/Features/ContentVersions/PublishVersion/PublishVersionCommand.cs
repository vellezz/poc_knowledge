using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

public sealed record PublishVersionCommand(Guid VersionId, string? Comment) : ICommand;
