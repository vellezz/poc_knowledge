using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

public sealed record WithdrawVersion(Guid VersionId, string? Comment) : ICommand;
