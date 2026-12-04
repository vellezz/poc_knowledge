using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites.Events;

namespace Materials.Domain.Library.Favorites;

// The subject is a content or a course of the catalog, named by its kind and identifier only.
public sealed class Favorite : AggregateRoot<FavoriteId>
{
    private Favorite()
    {
    }

    private Favorite(FavoriteId id, UserId userId, FavoriteKind kind, Guid subjectId, DateTimeOffset addedAt)
        : base(id)
    {
        UserId = userId;
        Kind = kind;
        SubjectId = subjectId;
        AddedAt = addedAt;
    }

    public UserId UserId { get; private set; }

    public FavoriteKind Kind { get; private set; }

    public Guid SubjectId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public static Favorite Add(UserId userId, FavoriteKind kind, Guid subjectId, DateTimeOffset at)
    {
        var favorite = new Favorite(FavoriteId.New(), userId, kind, subjectId, at);
        favorite.Raise(new FavoriteAdded(userId, kind, subjectId, at));
        return favorite;
    }
}
