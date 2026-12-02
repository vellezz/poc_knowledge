using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.GetOfflinePackage;

/// <summary>Paczka offline (<c>GET /v1/catalog/contents/{slug}/offline</c>).</summary>
public sealed record GetOfflinePackage(ReaderContext Reader, string Slug) : IRequest<Result<OfflinePackage>>;
