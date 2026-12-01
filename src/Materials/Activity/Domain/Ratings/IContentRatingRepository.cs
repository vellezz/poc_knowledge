namespace Materials.Activity.Domain.Ratings;

public interface IContentRatingRepository
{
    /// <summary>
    /// Zapis oceny regułą <see cref="Common.LatestWins"/>: zmienia zapisaną ocenę, gdy nie jest późniejsza, albo dodaje nową
    /// do zapisu jednostki pracy; <c>true</c>, gdy stan się zmienił (także gdy wiersz zatwierdzony w międzyczasie przegrał z oceną).
    /// </summary>
    Task<bool> ApplyLatestAsync(ContentRating rating, CancellationToken ct);
}
