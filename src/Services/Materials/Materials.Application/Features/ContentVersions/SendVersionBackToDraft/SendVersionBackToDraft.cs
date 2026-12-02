using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SendVersionBackToDraft;

/// <summary>Redaktor cofa zatwierdzoną wersję materiału do szkicu (<c>POST /v1/editorial/versions/{id}/send-back</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record SendVersionBackToDraft(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
