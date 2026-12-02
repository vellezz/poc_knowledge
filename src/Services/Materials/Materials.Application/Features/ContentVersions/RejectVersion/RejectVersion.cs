using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.RejectVersion;

/// <summary>Recenzent odrzuca wersję materiału w recenzji z uwagą dla autora (<c>POST /v1/editorial/versions/{id}/reject</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record RejectVersion(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
