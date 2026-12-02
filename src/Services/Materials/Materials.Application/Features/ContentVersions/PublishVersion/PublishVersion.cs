using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.PublishVersion;

/// <summary>Redaktor publikuje zatwierdzoną wersję materiału (<c>POST /v1/editorial/versions/{id}/publish</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record PublishVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
