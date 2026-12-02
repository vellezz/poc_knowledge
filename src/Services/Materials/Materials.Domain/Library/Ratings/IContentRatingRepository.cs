using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Ratings;

public interface IContentRatingRepository
{
    /// <summary>Ocena materiału przez użytkownika albo <c>null</c>.</summary>
    Task<ContentRating?> FindAsync(UserId userId, Guid contentId, CancellationToken ct);

    void Add(ContentRating rating);
}
