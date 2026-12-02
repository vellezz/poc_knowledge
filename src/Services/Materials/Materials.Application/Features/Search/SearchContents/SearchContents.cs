using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SearchContents;

/// <summary>
/// Wyszukiwanie materiałów (<c>GET /v1/catalog/search</c>). <paramref name="Experience"/> i <paramref name="Language"/>
/// to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SearchContents(
    string? Experience, string? Language, string? Q, string? Type, string? Tag, string? Level, string? AgeBand, string? Cursor, int? Limit)
    : IRequest<Result<SearchPage>>;
