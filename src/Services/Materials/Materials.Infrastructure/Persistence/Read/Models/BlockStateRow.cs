namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Stan pozycji listy do odhaczania (blok <c>checklist</c>).</summary>
internal sealed class BlockStateRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public string BlockId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public bool Done { get; set; }
    public DateTimeOffset At { get; set; }
}
