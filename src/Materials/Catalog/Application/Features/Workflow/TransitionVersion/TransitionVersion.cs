using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Przejście wersji (<c>POST /v1/editorial/versions/{id}/transitions</c>); <paramref name="To"/> to tekst stanu docelowego.</summary>
public sealed record TransitionVersion(Guid VersionId, string? To, string? Comment, string UserId, EditorialGrants Grants) : IRequest<Result<TransitionResult>>;
