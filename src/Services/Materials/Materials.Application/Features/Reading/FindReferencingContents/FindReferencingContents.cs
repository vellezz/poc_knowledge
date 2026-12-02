using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.FindReferencingContents;

/// <summary>
/// Opublikowane materiały wskazujące kod (<c>GET /v1/catalog/references</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler (400 <c>invalid_experience</c>,
/// <c>invalid_language</c>).
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record FindReferencingContents(
    ExperienceCode? Experience, LanguageCode? Language, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;
