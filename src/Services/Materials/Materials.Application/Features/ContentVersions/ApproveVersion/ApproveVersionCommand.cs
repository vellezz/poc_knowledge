using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

public sealed record ApproveVersionCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
