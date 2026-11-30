namespace Materials.Activity.Entities;

/// <summary>Stan pozycji listy do odhaczania (blok <c>checklist</c>); wygrywa zdarzenie o najpóźniejszym czasie klienta.</summary>
public class BlockState
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public string BlockId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public bool Done { get; set; }
    public DateTimeOffset At { get; set; }
}
