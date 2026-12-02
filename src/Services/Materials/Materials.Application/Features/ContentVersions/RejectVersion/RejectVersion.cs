using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record RejectVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
