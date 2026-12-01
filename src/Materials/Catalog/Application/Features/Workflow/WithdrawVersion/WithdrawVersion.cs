using Materials.Catalog.Application.Common;
using Materials.Shared.Application.Pipeline;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Redaktor wycofuje opublikowaną wersję materiału (<c>POST /v1/editorial/versions/{id}/withdraw</c>).</summary>
public sealed record WithdrawVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
