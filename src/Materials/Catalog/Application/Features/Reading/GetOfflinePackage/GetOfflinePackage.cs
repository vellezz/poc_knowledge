using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Paczka offline (<c>GET /v1/catalog/contents/{slug}/offline</c>).</summary>
public sealed record GetOfflinePackage(ReaderContext Reader, string Slug) : IRequest<Result<OfflinePackage>>;
