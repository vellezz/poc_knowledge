using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Reading;

/// <summary>Szczegóły materiału (<c>GET /v1/catalog/contents/{slug}</c>).</summary>
public sealed record GetPublishedContent(ReaderContext Reader, string Slug) : IRequest<Result<ContentDetail>>;
