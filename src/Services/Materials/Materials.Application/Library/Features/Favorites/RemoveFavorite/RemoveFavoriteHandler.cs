using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Favorites;

namespace Materials.Application.Library.Features.Favorites.RemoveFavorite;

/// <summary>
/// Usuwa wpis ulubionych użytkownika (twardo, dane osobowe; bez zdarzenia). Brak wpisu to też sukces. Razem ze skutkiem
/// zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class RemoveFavoriteHandler(IProcessedClientEventRepository processed, IFavoriteRepository favorites, ICurrentUser user, IClock clock)
    : ICommandHandler<RemoveFavorite>
{
    public async Task<Result> Handle(RemoveFavorite command, CancellationToken cancellationToken)
    {
        var userId = user.LibraryUserId();
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        var favorite = await favorites.FindAsync(userId, command.ContentId, cancellationToken);
        if (favorite is null) return Result.Success();
        favorites.Remove(favorite);
        return Result.Success();
    }
}
