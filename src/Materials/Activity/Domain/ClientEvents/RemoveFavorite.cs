namespace Materials.Activity.Domain.ClientEvents;

/// <summary>
/// <c>favorite_removed</c>: usunięcie własnego wiersza ulubionych. Nie wymaga dostępności materiału w Katalogu —
/// użytkownik musi móc usunąć wiersz także po usunięciu materiału albo zmianie jego experience.
/// </summary>
public sealed record RemoveFavorite(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId) : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.FavoriteRemoved;
}
