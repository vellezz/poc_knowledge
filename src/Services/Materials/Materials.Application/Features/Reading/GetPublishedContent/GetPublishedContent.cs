using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.GetPublishedContent;

/// <summary>
/// Szczegóły materiału (<c>GET /v1/catalog/contents/{slug}</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetPublishedContent(string? Experience, string? Language, string Slug) : IRequest<Result<ContentDetail>>;
