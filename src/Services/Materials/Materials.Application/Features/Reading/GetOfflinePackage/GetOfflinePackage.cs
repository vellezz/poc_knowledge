using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetOfflinePackage;

/// <summary>
/// Paczka offline (<c>GET /v1/catalog/contents/{slug}/offline</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetOfflinePackage(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<OfflinePackage>>;
