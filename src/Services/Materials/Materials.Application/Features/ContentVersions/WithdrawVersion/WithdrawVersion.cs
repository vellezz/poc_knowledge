using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record WithdrawVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
