namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>Stan pozycji listy do odhaczania (blok <c>checklist</c>); wygrywa zdarzenie o najpóźniejszym czasie klienta.</summary>
public class BlockState
{
    /// <summary>Najdłuższe id bloku i pozycji (markdown nie ogranicza długości id; dłuższe zdarzenie to <c>invalid_value</c>).</summary>
    public const int MaxIdLength = 200;

    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public string BlockId { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public bool Done { get; set; }
    public DateTimeOffset At { get; set; }
}
