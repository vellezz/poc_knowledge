using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

/// <summary>
/// Podpowiedzi w trakcie pisania (<c>GET /v1/catalog/search/suggest</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SuggestContents(string? Experience, string? Language, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
