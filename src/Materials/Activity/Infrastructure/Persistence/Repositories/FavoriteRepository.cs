using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Favorites;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Infrastructure.Persistence.Repositories;

internal sealed class FavoriteRepository(ActivityWriteDbContext db) : IFavoriteRepository
{
    public Task<bool> ExistsAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.Favorites.AnyAsync(f => f.UserId == userId && f.ContentId == contentId, ct);

    public void Add(Favorite favorite) => db.Favorites.Add(favorite);

    public Task RemoveAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.Favorites.Where(f => f.UserId == userId && f.ContentId == contentId).ExecuteDeleteAsync(ct);
}
