using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading;

/// <summary>Szczegóły materiału (<c>GET /v1/catalog/contents/{slug}</c>).</summary>
public sealed record GetPublishedContent(ReaderContext Reader, string Slug) : IRequest<Result<ContentDetail>>;
