namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>Ocena materiału 1–5 (wspólna dla języków); wygrywa ocena o najpóźniejszym czasie klienta.</summary>
public class ContentRating
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ContentId { get; set; }
    public int Rating { get; set; }
    public DateTimeOffset At { get; set; }
}
