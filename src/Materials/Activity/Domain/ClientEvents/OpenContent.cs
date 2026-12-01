namespace Materials.Activity.Domain.ClientEvents;

/// <summary><c>content_opened</c>: otwarcie materiału w wersji.</summary>
public sealed record OpenContent(Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Guid VersionId)
    : ContentVersionEvent(ClientEventId, OccurredAt, ContentId, VersionId)
{
    public override string Type => ClientEventTypes.ContentOpened;
}
