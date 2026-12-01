namespace Materials.Shared.Outbox;

/// <summary>Zdarzenie domenowe zapisane w tej samej transakcji co zmiana danych, czekające na wysyłkę.</summary>
/// <remarks>Tabelę mapuje konfiguracja każdego modułu osobno (własny prefiks i schemat).</remarks>
public class OutboxMessage
{
    public Guid Id { get; set; }

    /// <summary>Nazwa rekordu kontraktu z <c>Materials.Contracts</c>.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>JSON rekordu kontraktu (System.Text.Json, ustawienia webowe).</summary>
    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }
}
