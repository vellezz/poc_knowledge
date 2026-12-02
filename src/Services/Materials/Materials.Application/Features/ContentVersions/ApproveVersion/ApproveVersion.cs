using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.ApproveVersion;

/// <summary>Recenzent zatwierdza wersję materiału w recenzji (<c>POST /v1/editorial/versions/{id}/approve</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ApproveVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
