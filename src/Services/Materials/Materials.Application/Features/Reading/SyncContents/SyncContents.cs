using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

/// <summary>
/// Synchronizacja różnicowa (<c>GET /v1/catalog/sync?since</c>). <paramref name="Experience"/> i
/// <paramref name="Language"/> to parametry żądania, jakie przyszły; sprawdza je handler.
/// </summary>
[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SyncContents(string? Experience, string? Language, string? Since) : IRequest<Result<SyncResult>>;
