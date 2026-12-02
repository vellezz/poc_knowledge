using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record SendVersionBackToDraft(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
