using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

public sealed record PublishVersionCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
