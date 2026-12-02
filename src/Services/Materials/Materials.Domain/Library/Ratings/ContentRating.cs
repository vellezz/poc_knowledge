using Materials.Domain.Library.Common;
using Materials.Domain.Library.Ratings.Events;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Ratings;

/// <summary>
/// Ocena materiału przez użytkownika (wspólna dla języków), jedna na materiał. Wygrywa ocena o najpóźniejszym czasie
/// klienta (<see cref="LatestWins"/>); ocena starsza od zapisanej jest zastosowana, ale niczego nie zmienia i nie emituje zdarzenia.
/// </summary>
public sealed class ContentRating : AggregateRoot<ContentRatingId>
{
    private ContentRating()
    {
    }

    private ContentRating(ContentRatingId id, UserId userId, Guid contentId, Rating rating, DateTimeOffset at)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        Rating = rating;
        At = at;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public Rating Rating { get; private set; }

    /// <summary>Czas klienta oceny.</summary>
    public DateTimeOffset At { get; private set; }

    /// <summary>Ocena zgłoszona w zdarzeniu; zapis łączy ją z zapisaną regułą „wygrywa najpóźniejsza”.</summary>
    public static ContentRating Submit(UserId userId, Guid contentId, Rating rating, DateTimeOffset at)
        => new(ContentRatingId.New(), userId, contentId, rating, at);

    /// <summary>Ocena zmieniła zapisany stan: <see cref="ContentRated"/>.</summary>
    public void RecordRated() => Raise(new ContentRated(UserId, ContentId, Rating.Value, At));
}
