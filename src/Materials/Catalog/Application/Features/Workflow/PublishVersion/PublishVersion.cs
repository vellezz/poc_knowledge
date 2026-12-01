using Materials.Catalog.Application.Common;
using Materials.Shared.Application.Pipeline;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Redaktor publikuje zatwierdzoną wersję materiału (<c>POST /v1/editorial/versions/{id}/publish</c>).</summary>
public sealed record PublishVersion(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
