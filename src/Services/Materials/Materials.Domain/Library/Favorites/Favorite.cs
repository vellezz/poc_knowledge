using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites.Events;

namespace Materials.Domain.Library.Favorites;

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

    public static Favorite Add(UserId userId, Guid contentId, DateTimeOffset at)
    {
        var favorite = new Favorite(FavoriteId.New(), userId, contentId, at);
        favorite.Raise(new FavoriteAdded(userId, contentId, at));
        return favorite;
    }
}
