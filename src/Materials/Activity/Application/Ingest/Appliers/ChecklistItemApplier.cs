using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Ingest.Appliers;

/// <summary>
/// <c>checklist_item</c>: stan pozycji listy do odhaczania. Para (blok, pozycja) musi należeć do list wersji;
/// wygrywa zdarzenie o najpóźniejszym czasie klienta (starsze jest zastosowane, ale nie zmienia stanu).
/// </summary>
internal sealed class ChecklistItemApplier(ActivityDbContext db, EventChecks checks) : IClientEventApplier
{
    public string Type => ClientEventTypes.ChecklistItem;

    public async Task<Preparation> PrepareAsync(IncomingEvent incoming, CancellationToken ct)
    {
        if (incoming.Event is not { BlockId: { Length: > 0 and <= BlockState.MaxIdLength } blockId,
                ItemId: { Length: > 0 and <= BlockState.MaxIdLength } itemId, Done: not null })
            return Preparation.Ignore(IgnoreReason.InvalidValue);

        var preparation = await checks.VersionAsync(incoming, ct);
        if (preparation.Version is not { } version)
            return preparation;

        var items = await checks.ChecklistItemsAsync(version.VersionId, ct);
        return items.Contains(new ChecklistItemRef(blockId, itemId)) ? preparation : Preparation.Ignore(IgnoreReason.UnknownChecklistItem);
    }

    public async Task ApplyAsync(IncomingEvent incoming, Preparation preparation, CancellationToken ct)
    {
        var userId = incoming.UserId;
        var contentId = preparation.Version!.ContentId;
        var blockId = incoming.Event.BlockId!;
        var itemId = incoming.Event.ItemId!;
        var done = incoming.Event.Done!.Value;
        var at = incoming.OccurredAt;
        var row = db.BlockStates.Where(b => b.UserId == userId && b.ContentId == contentId && b.BlockId == blockId && b.ItemId == itemId);

        await LatestWins.ApplyAsync(
            () => row.Where(b => b.At <= at).ExecuteUpdateAsync(s => s.SetProperty(b => b.Done, done).SetProperty(b => b.At, at), ct),
            () => row.AnyAsync(ct),
            () => db.BlockStates.Add(new BlockState
            {
                Id = Guid.CreateVersion7(), UserId = userId, ContentId = contentId, BlockId = blockId, ItemId = itemId, Done = done, At = at,
            }));
    }
}
