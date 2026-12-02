using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class FavoriteRepository(MaterialsWriteDbContext db) : IFavoriteRepository
{
    public Task<bool> ExistsAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.Favorites.AnyAsync(f => f.UserId == userId && f.ContentId == contentId, ct);

    public void Add(Favorite favorite) => db.Favorites.Add(favorite);

    public Task RemoveAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.Favorites.Where(f => f.UserId == userId && f.ContentId == contentId).ExecuteDeleteAsync(ct);
}
