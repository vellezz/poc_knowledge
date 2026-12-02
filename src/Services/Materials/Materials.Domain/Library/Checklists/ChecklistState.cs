using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Library.Checklists;

/// <summary>
/// Stan pozycji listy do odhaczania (blok <c>checklist</c>) w materiale, wspólny dla języków. Id bloku i pozycji mają
/// 1–<see cref="MaxIdLength"/> znaków (markdown nie ogranicza ich długości). Wygrywa zdarzenie o najpóźniejszym czasie klienta
/// (<see cref="LatestWins"/>); starsze niczego nie zmienia.
/// </summary>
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

    /// <summary>Czas klienta zdarzenia.</summary>
    public DateTimeOffset At { get; private set; }

    /// <summary>Pierwsze odhaczenie albo odznaczenie pozycji.</summary>
    public static ChecklistState Mark(UserId userId, Guid contentId, string blockId, string itemId, bool done, DateTimeOffset at)
        => new(ChecklistStateId.New(), userId, contentId, blockId, itemId, done, at);

    /// <summary>Kolejne zdarzenie pozycji zmienia stan, gdy nie jest starsze od zapisanego.</summary>
    public Result MarkAgain(bool done, DateTimeOffset at)
    {
        if (!LatestWins.Overrides(At, at)) return Result.Success();
        Done = done;
        At = at;
        return Result.Success();
    }
}
