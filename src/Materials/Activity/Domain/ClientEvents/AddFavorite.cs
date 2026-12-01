namespace Materials.Activity.Domain.ClientEvents;

/// <summary><c>favorite_added</c>: materiał do ulubionych (wspólnych dla języków).</summary>
public sealed record AddFavorite(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId) : ClientEvent(ClientEventId, OccurredAt)
{
    public override string Type => ClientEventTypes.FavoriteAdded;
}
