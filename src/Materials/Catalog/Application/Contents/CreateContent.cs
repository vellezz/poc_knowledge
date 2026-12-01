using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Contents;

/// <summary>Nowy materiał (<c>POST /admin/contents</c>).</summary>
public sealed record CreateContent(string? Slug, string? Type) : IRequest<Result<Guid>>;
