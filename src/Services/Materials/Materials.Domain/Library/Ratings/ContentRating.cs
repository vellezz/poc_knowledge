using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Ratings.Events;

namespace Materials.Domain.Library.Ratings;

public sealed class ContentRating : AggregateRoot<ContentRatingId>
{
    public const int MinRating = 1;
    public const int MaxRating = 5;

    private ContentRating()
    {
    }

    private ContentRating(ContentRatingId id, UserId userId, Guid contentId, int rating, DateTimeOffset at)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        Rating = rating;
        At = at;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public int Rating { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static Result<ContentRating> Submit(UserId userId, Guid contentId, int rating, DateTimeOffset at)
    {
        if (rating is < MinRating or > MaxRating) return LibraryErrors.RatingOutOfRange;
        var contentRating = new ContentRating(ContentRatingId.New(), userId, contentId, rating, at);
        contentRating.Raise(new ContentRated(userId, contentId, rating, at));
        return contentRating;
    }

    public Result Replace(int rating, DateTimeOffset at)
    {
        if (rating is < MinRating or > MaxRating) return LibraryErrors.RatingOutOfRange;
        if (!LatestWins.Overrides(At, at)) return Result.Success();
        Rating = rating;
        At = at;
        Raise(new ContentRated(UserId, ContentId, rating, at));
        return Result.Success();
    }
}
