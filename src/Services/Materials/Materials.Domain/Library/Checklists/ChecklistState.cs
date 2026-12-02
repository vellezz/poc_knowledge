using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Checklists;

/// <summary>
/// Stan pozycji listy do odhaczania (blok <c>checklist</c>) w materiale, wspólny dla języków. Wygrywa zdarzenie o
/// najpóźniejszym czasie klienta (<see cref="LatestWins"/>); starsze jest zastosowane, ale nie zmienia stanu.
/// </summary>
public sealed class ChecklistState : AggregateRoot<ChecklistStateId>
{
    private ChecklistState()
    {
        BlockId = ItemId = string.Empty;
    }

    private ChecklistState(ChecklistStateId id, UserId userId, Guid contentId, ChecklistItem item, bool done, DateTimeOffset at)
        : base(id)
    {
        UserId = userId;
        ContentId = contentId;
        BlockId = item.BlockId;
        ItemId = item.ItemId;
        Done = done;
        At = at;
    }

    public UserId UserId { get; private set; }

    public Guid ContentId { get; private set; }

    /// <summary>Pozycja listy (<see cref="ChecklistItem"/>): id bloku.</summary>
    public string BlockId { get; private set; }

    /// <summary>Pozycja listy (<see cref="ChecklistItem"/>): id pozycji.</summary>
    public string ItemId { get; private set; }

    public bool Done { get; private set; }

    /// <summary>Czas klienta zdarzenia.</summary>
    public DateTimeOffset At { get; private set; }

    /// <summary>Stan zgłoszony w zdarzeniu; zapis łączy go z zapisanym regułą „wygrywa najpóźniejszy”.</summary>
    public static ChecklistState Mark(UserId userId, Guid contentId, ChecklistItem item, bool done, DateTimeOffset at)
        => new(ChecklistStateId.New(), userId, contentId, item, done, at);
}
