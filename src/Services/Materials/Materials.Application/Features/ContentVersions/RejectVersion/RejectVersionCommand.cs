using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

public sealed record RejectVersionCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
