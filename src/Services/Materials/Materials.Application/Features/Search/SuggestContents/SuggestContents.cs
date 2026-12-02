using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

/// <summary>
/// Podpowiedzi w trakcie pisania (<c>GET /v1/catalog/search/suggest</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SuggestContents(ExperienceCode? Experience, LanguageCode? Language, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
