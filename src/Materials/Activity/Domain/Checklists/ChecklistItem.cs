using System.Diagnostics.CodeAnalysis;

namespace Materials.Activity.Domain.Checklists;

/// <summary>
/// Pozycja listy do odhaczania w treści: id bloku <c>checklist</c> i id pozycji, każde 1–<see cref="MaxIdLength"/> znaków
/// (markdown nie ogranicza długości id; dłuższe zdarzenie to <c>invalid_value</c>).
/// </summary>
public sealed record ChecklistItem
{
    public const int MaxIdLength = 200;

    private ChecklistItem(string blockId, string itemId)
    {
        BlockId = blockId;
        ItemId = itemId;
    }

    public string BlockId { get; }

    public string ItemId { get; }

    public static bool TryCreate(string? blockId, string? itemId, [NotNullWhen(true)] out ChecklistItem? item)
    {
        item = blockId is { Length: > 0 and <= MaxIdLength } && itemId is { Length: > 0 and <= MaxIdLength }
            ? new ChecklistItem(blockId, itemId)
            : null;
        return item is not null;
    }
}
