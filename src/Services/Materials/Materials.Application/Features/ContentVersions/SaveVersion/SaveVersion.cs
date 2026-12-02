using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command) : ICommand, IRerunnableCommand;
