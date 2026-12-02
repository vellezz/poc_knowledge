using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Favorites.AddFavorite;

/// <summary>
/// Zdarzenie klienta <c>favorite_added</c>: materiał do ulubionych (wspólnych dla języków). Wysyła je partia
/// (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record AddFavorite(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId)
    : ICommand, IRerunnableCommand;
