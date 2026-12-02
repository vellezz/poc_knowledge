using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Workflow;

/// <summary>Miękkie usunięcie materiału (<c>DELETE /v1/editorial/contents/{id}</c>).</summary>
public sealed record DeleteContent(Guid ContentId, string UserId, EditorialGrants Grants) : IRequest<Result<Done>>;
