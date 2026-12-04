using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Checklists;

public sealed class ChecklistState : AggregateRoot<ChecklistStateId>
{
    public const int MaxIdLength = 200;

    private ChecklistState()
    {
        BlockId = ItemId = string.Empty;
    }

    private ChecklistState(ChecklistStateId id, UserId userId, Guid contentId, string blockId, string itemId, bool done, DateTimeOffset at)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        BlockId = blockId;
        ItemId = itemId;
        Done = done;
        At = at;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    public string BlockId { get; private set; }

    public string ItemId { get; private set; }

    public bool Done { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static Result<ChecklistState> Mark(
        UserId userId, Guid contentId, IReadOnlyCollection<ChecklistItemRef> checklist, ChecklistItemRef item, bool done, DateTimeOffset at)
    {
        if (!IsWellFormed(item.BlockId)) return ChecklistStateErrors.InvalidId("blockId");
        if (!IsWellFormed(item.ItemId)) return ChecklistStateErrors.InvalidId("itemId");
        if (!checklist.Contains(item)) return ChecklistStateErrors.UnknownItem;
        return new ChecklistState(ChecklistStateId.New(), userId, contentId, item.BlockId, item.ItemId, done, at);
    }

    public Result MarkAgain(IReadOnlyCollection<ChecklistItemRef> checklist, bool done, DateTimeOffset at)
    {
        if (!checklist.Contains(new ChecklistItemRef(BlockId, ItemId))) return ChecklistStateErrors.UnknownItem;
        if (!LatestWins.Overrides(At, at)) return Result.Success();
        Done = done;
        At = at;
        return Result.Success();
    }

    private static bool IsWellFormed(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= MaxIdLength;
}
