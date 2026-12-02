using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

/// <summary>
/// Lista materiałów czytelnika (<c>GET /v1/catalog/contents</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record ListPublishedContents(string? Experience, string? Language, ContentListQuery Query)
    : IRequest<Result<Page<ContentSummary>>>;
