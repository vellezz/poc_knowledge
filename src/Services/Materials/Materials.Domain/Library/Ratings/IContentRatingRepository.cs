using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Ratings;

public interface IContentRatingRepository
{
    Task<ContentRating?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    void Add(ContentRating rating);
}
