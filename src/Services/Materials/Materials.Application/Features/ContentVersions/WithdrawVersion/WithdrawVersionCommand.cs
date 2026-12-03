using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

public sealed record WithdrawVersionCommand(Guid VersionId, string? Comment) : ICommand<Result<WrittenVersion>>;
