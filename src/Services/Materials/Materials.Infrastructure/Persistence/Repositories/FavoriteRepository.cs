using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class FavoriteRepository(MaterialsDbContext db) : IFavoriteRepository
{
    public Task<Favorite?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.Favorites.SingleOrDefaultAsync(f => f.UserId == userId && f.ContentId == contentId, ct);

    public void Add(Favorite favorite) => db.Favorites.Add(favorite);

    public void Remove(Favorite favorite) => db.Favorites.Remove(favorite);
}
