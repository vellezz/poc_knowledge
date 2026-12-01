namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>
/// Zastosowane zdarzenie klienta. Indeks unikalny (<see cref="UserId"/>, <see cref="ClientEventId"/>) odrzuca
/// powtórnie wysłane zdarzenia offline; wiersz powstaje w tej samej transakcji co zmiana, którą zdarzenie wywołało.
/// </summary>
public class ProcessedClientEvent
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid ClientEventId { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}
