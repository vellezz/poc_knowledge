using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record PublishVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
