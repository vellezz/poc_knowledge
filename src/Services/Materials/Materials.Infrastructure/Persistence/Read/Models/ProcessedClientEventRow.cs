namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Zastosowane zdarzenie klienta (znacznik idempotencji zdarzeń offline).</summary>
internal sealed class ProcessedClientEventRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ClientEventId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}
