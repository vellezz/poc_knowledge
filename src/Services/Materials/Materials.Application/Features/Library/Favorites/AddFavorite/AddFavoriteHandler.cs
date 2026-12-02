using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Features.Library.Ports;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Favorites;

namespace Materials.Application.Features.Library.Favorites.AddFavorite;

/// <summary>
/// Sprawdza materiał w Katalogu i dodaje wpis ulubionych (<see cref="Favorite.Add"/>), jeśli go nie ma — ponowne dodanie
/// niczego nie zmienia. Razem ze skutkiem zapisuje znacznik zdarzenia (<see cref="ProcessedClientEvent"/>).
/// </summary>
internal sealed class AddFavoriteHandler(
    IProcessedClientEventRepository processed, IFavoriteRepository favorites, ICatalogFacts catalog, ICurrentUser user, IClock clock)
    : ICommandHandler<AddFavorite>
{
    public async Task<Result> Handle(AddFavorite command, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return failure;
        if (await processed.ExistsAsync(userId, command.ClientEventId, cancellationToken)) return ProcessedClientEventErrors.AlreadyApplied;
        var content = await catalog.GetContentAsync(command.ContentId, cancellationToken);
        if (content is null) return LibraryErrors.UnknownContent;
        if (!content.Serves(command.Experience)) return LibraryErrors.NotInExperience;
        processed.Add(ProcessedClientEvent.For(userId, command.ClientEventId, clock.UtcNow));
        if (await favorites.FindAsync(userId, command.ContentId, cancellationToken) is not null) return Result.Success();
        favorites.Add(Favorite.Add(userId, command.ContentId, command.OccurredAt));
        return Result.Success();
    }
}
