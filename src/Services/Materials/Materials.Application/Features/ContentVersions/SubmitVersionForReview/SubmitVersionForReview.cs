using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.ContentVersions.SubmitVersionForReview;

/// <summary>Autor oddaje szkic wersji materiału do recenzji (<c>POST /v1/editorial/versions/{id}/submit</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record SubmitVersionForReview(Guid VersionId, string? Comment) : ICommand, IRerunnableCommand;
