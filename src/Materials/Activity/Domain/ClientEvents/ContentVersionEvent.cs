namespace Materials.Activity.Domain.ClientEvents;

/// <summary>Zdarzenie dotyczące konkretnej wersji materiału: wersja musi być dostępna, tego materiału i w experience czytelnika.</summary>
public abstract record ContentVersionEvent(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Guid VersionId)
    : ClientEvent(ClientEventId, OccurredAt);
