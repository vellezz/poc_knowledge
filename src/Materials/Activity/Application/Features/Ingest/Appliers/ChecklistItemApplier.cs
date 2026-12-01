using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.Checklists;
using Materials.Activity.Domain.ClientEvents;

namespace Materials.Activity.Application.Features.Ingest.Appliers;

/// <summary>
/// <c>checklist_item</c>: stan pozycji listy do odhaczania. Para (blok, pozycja) musi należeć do list wersji;
/// wygrywa zdarzenie o najpóźniejszym czasie klienta (starsze jest zastosowane, ale nie zmienia stanu).
/// </summary>
internal sealed class ChecklistItemApplier(EventChecks checks, IChecklistStateRepository checklists) : ClientEventApplier<MarkChecklistItem>
{
    public override string Type => ClientEventTypes.ChecklistItem;

    protected override async Task<Preparation> PrepareAsync(IncomingEvent incoming, MarkChecklistItem e, CancellationToken ct)
    {
        var preparation = await checks.VersionAsync(e, incoming.Experience, ct);
        if (preparation.Version is not { } version)
            return preparation;

        var items = await checks.ChecklistItemsAsync(version.VersionId, ct);
        return items.Contains(new ChecklistItemRef(e.Item.BlockId, e.Item.ItemId)) ? preparation : Preparation.Ignore(IgnoreReason.UnknownChecklistItem);
    }

    protected override Task ApplyAsync(IncomingEvent incoming, MarkChecklistItem e, Preparation preparation, CancellationToken ct)
        => checklists.ApplyLatestAsync(ChecklistState.Mark(incoming.UserId, preparation.Version!.ContentId, e.Item, e.Done, e.OccurredAt), ct);
}
