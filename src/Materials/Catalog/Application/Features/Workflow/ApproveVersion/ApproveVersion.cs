using Materials.Catalog.Application.Common;
using Materials.Shared.Application.Pipeline;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Recenzent zatwierdza wersję w recenzji (<c>POST /v1/editorial/versions/{id}/approve</c>).</summary>
public sealed record ApproveVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
