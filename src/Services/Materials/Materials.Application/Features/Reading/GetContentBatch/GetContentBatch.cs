using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.GetContentBatch;

/// <summary>
/// Wiele materiałów naraz (<c>POST /v1/catalog/contents/batch</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetContentBatch(ExperienceCode? Experience, LanguageCode? Language, IReadOnlyList<Guid>? Ids, IReadOnlyList<string>? Slugs)
    : IRequest<Result<IReadOnlyList<ContentSummary>>>;
