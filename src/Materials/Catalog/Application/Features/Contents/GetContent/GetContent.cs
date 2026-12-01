using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Contents;

/// <summary>Materiał z listą wersji (<c>GET /admin/contents/{id}</c>).</summary>
public sealed record GetContent(Guid ContentId) : IRequest<Result<ContentDetail>>;
