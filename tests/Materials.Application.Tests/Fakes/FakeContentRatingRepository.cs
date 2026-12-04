using Materials.Domain.Library.Common;
using Materials.Domain.Library.Ratings;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeContentRatingRepository : IContentRatingRepository
{
    public PendingList<ContentRating> Store { get; } = new();

    public List<ContentRating> Items => Store.Items;

    public Task<ContentRating?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(r => r.UserId == userId && r.ContentId == contentId));

    public void Add(ContentRating rating) => Store.Add(rating);
}
