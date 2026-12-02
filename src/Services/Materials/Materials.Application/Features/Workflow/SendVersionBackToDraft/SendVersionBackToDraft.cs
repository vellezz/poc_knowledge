using Materials.Application.Common;
using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Workflow;

/// <summary>Redaktor cofa zatwierdzoną wersję do szkicu (<c>POST /v1/editorial/versions/{id}/send-back</c>).</summary>
public sealed record SendVersionBackToDraft(Guid VersionId, string? Comment, string UserId, EditorialGrants Grants)
    : ICatalogCommand<TransitionResult>, IRerunnableCommand;
