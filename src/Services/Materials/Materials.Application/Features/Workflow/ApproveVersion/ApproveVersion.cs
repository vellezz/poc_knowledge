using Materials.Application.Common;
using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Workflow;

/// <summary>Recenzent zatwierdza wersję w recenzji (<c>POST /v1/editorial/versions/{id}/approve</c>).</summary>
public sealed record ApproveVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
