namespace Materials.Domain.ContentVersions;

public sealed class VersionChecklistItem
{
    private VersionChecklistItem()
    {
        BlockId = ItemId = string.Empty;
    }

    internal VersionChecklistItem(string blockId, string itemId)
    {
        BlockId = blockId;
        ItemId = itemId;
    }

    public string BlockId { get; private set; }

    public string ItemId { get; private set; }
}
