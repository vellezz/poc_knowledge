using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.WithdrawVersion;

/// <summary>Redaktor wycofuje opublikowaną wersję materiału (<c>POST /v1/editorial/versions/{id}/withdraw</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record WithdrawVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
