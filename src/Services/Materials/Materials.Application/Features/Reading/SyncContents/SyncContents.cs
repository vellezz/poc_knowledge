using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

/// <summary>
/// Synchronizacja różnicowa (<c>GET /v1/catalog/sync?since</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania jako kody (<c>null</c>: brak albo zły format); ze słownikami sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SyncContents(ExperienceCode? Experience, LanguageCode? Language, string? Since) : IRequest<Result<SyncResult>>;
