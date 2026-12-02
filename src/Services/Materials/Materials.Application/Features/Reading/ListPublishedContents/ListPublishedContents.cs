using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

/// <summary>
/// Lista materiałów czytelnika (<c>GET /v1/catalog/contents</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record ListPublishedContents(ExperienceCode? Experience, LanguageCode? Language, ContentListQuery Query)
    : IRequest<Result<Page<ContentSummary>>>;
