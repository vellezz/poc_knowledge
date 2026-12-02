namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Ocena materiału 1–5 (wspólna dla języków).</summary>
internal sealed class ContentRatingRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public int Rating { get; set; }
    public DateTimeOffset At { get; set; }
}
