using Materials.Domain.Library.Checklists;

namespace Materials.Domain.Library.ClientEvents;

/// <summary><c>checklist_item</c>: odhaczenie albo odznaczenie pozycji listy w treści wersji.</summary>
public sealed record MarkChecklistItem(
    Guid ClientEventId, DateTimeOffset OccurredAt, Guid ContentId, Guid VersionId, ChecklistItem Item, bool Done)
    : ContentVersionEvent(ClientEventId, OccurredAt, ContentId, VersionId)
{
    public override string Type => ClientEventTypes.ChecklistItem;
}
