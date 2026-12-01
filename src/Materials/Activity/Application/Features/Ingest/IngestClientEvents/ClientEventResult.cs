namespace Materials.Activity.Application.Features.Ingest;

/// <summary>Wynik jednego zdarzenia partii: <see cref="Status"/> z <see cref="ClientEventStatus"/>, <see cref="Reason"/> tylko dla <c>ignored</c>.</summary>
public sealed record ClientEventResult(Guid ClientEventId, string Status, string? Reason = null)
{
    public static ClientEventResult Applied(Guid id) => new(id, ClientEventStatus.Applied);

    public static ClientEventResult Duplicate(Guid id) => new(id, ClientEventStatus.Duplicate);

    public static ClientEventResult Ignored(Guid id, string reason) => new(id, ClientEventStatus.Ignored, reason);
}
