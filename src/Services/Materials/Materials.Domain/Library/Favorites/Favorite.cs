using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites.Events;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Favorites;

/// <summary>
/// Materiał w ulubionych użytkownika: jeden wiersz na materiał, wspólny dla języków. Usunięcie z ulubionych kasuje wiersz
/// (dane osobowe) i nie emituje zdarzenia; ponowne dodanie istniejącego niczego nie zmienia.
/// </summary>
public sealed class Favorite : AggregateRoot<FavoriteId>
{
    private Favorite()
    {
    }

    private Favorite(FavoriteId id, UserId userId, Guid contentId, DateTimeOffset addedAt)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        AddedAt = addedAt;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    /// <summary>Nowy wpis ulubionych (wywołujący sprawdził, że go nie ma): <see cref="FavoriteAdded"/>.</summary>
    public static Favorite Add(UserId userId, Guid contentId, DateTimeOffset at)
    {
        var favorite = new Favorite(FavoriteId.New(), userId, contentId, at);
        favorite.Raise(new FavoriteAdded(userId, contentId, at));
        return favorite;
    }
}
