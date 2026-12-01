using Materials.Catalog.Application.Common;
using Materials.Shared.Application.Pipeline;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Recenzent odrzuca wersję w recenzji; komentarz jest wymagany i zostaje przy wersji jako uwaga recenzji (<c>POST /v1/editorial/versions/{id}/reject</c>).</summary>
public sealed record RejectVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
