using Materials.Domain.Library.Common;
using Materials.Domain.Library.Favorites;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeFavoriteRepository : IFavoriteRepository
{
    public PendingList<Favorite> Store { get; } = new();

    public List<Favorite> Items => Store.Items;

    public Task<Favorite?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(f => f.UserId == userId && f.ContentId == contentId));

    public void Add(Favorite favorite) => Store.Add(favorite);

    public void Remove(Favorite favorite) => Items.Remove(favorite);
}
