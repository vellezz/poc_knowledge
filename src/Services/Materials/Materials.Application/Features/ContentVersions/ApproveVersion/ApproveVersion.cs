using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ApproveVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
