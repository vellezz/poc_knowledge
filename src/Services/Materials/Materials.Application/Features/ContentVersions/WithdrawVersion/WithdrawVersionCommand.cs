using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

public sealed record WithdrawVersionCommand(Guid VersionId, string? Comment) : ICommand;
