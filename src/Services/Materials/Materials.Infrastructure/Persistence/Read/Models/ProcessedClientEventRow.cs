namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ProcessedClientEventRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ClientEventId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}
