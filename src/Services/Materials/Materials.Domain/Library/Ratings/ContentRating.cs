using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Ratings.Events;

namespace Materials.Domain.Library.Ratings;

/// <summary>
/// Ocena materiału przez użytkownika (<see cref="MinRating"/>–<see cref="MaxRating"/>, wspólna dla języków), jedna na materiał.
/// Wygrywa ocena o najpóźniejszym czasie klienta (<see cref="LatestWins"/>); ocena starsza od zapisanej niczego nie zmienia
/// i nie emituje zdarzenia.
/// </summary>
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

    /// <summary>Czas klienta oceny.</summary>
    public DateTimeOffset At { get; private set; }

    /// <summary>Pierwsza ocena materiału: <see cref="ContentRated"/>.</summary>
    public static ContentRating Submit(UserId userId, Guid contentId, int rating, DateTimeOffset at)
    {
        var contentRating = new ContentRating(ContentRatingId.New(), userId, contentId, rating, at);
        contentRating.Raise(new ContentRated(userId, contentId, rating, at));
        return contentRating;
    }

    /// <summary>Kolejna ocena zastępuje zapisaną, gdy nie jest od niej starsza: <see cref="ContentRated"/>.</summary>
    public Result Replace(int rating, DateTimeOffset at)
    {
        if (!LatestWins.Overrides(At, at)) return Result.Success();
        Rating = rating;
        At = at;
        Raise(new ContentRated(UserId, ContentId, rating, at));
        return Result.Success();
    }
}
