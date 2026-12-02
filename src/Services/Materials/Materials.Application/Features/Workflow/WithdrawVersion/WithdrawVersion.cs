using Materials.Application.Common;
using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Workflow;

/// <summary>Redaktor wycofuje opublikowaną wersję materiału (<c>POST /v1/editorial/versions/{id}/withdraw</c>).</summary>
public sealed record WithdrawVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
