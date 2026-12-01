using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Miękkie usunięcie materiału (<c>DELETE /admin/contents/{id}</c>).</summary>
public sealed record DeleteContent(Guid ContentId, string UserId) : IRequest<Result<Done>>;
