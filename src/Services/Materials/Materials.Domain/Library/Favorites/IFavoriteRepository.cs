using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Favorites;

public interface IFavoriteRepository
{
    Task<Favorite?> FindAsync(UserId userId, FavoriteKind kind, Guid subjectId, CancellationToken ct);

    void Add(Favorite favorite);

    void Remove(Favorite favorite);
}
