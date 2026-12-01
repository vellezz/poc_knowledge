using Materials.Catalog.Application.Common;
using Materials.Shared.Application.Pipeline;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Autor oddaje szkic wersji do recenzji (<c>POST /v1/editorial/versions/{id}/submit</c>).</summary>
public sealed record SubmitVersionForReview(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
