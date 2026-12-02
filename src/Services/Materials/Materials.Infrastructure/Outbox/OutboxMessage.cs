namespace Materials.Infrastructure.Outbox;

/// <summary>Zdarzenie domenowe zapisane w tej samej transakcji co zmiana danych, czekające na wysyłkę.</summary>
/// <remarks>
/// Wiersz ma dwa niezależne stany dostarczenia, po jednym na kanał (<see cref="OutboxChannel"/>):
/// <see cref="PublishedAt"/> — transport (broker; przy <c>Events:Transport = none</c> transport pusty) i
/// <see cref="HandledAt"/> — subskrybenci w procesie (gdy żaden subskrybent nie obsługuje typu, kanał kończy się od razu).
/// <see cref="SentAt"/> to stan łączny: wiersz jest skończony, gdy oba kanały go dostarczyły. Tabelę mapuje konfiguracja
/// każdego modułu osobno (własny prefiks i schemat).
/// </remarks>
public class OutboxMessage
{
    public Guid Id { get; set; }

    /// <summary>Nazwa rekordu kontraktu z <c>Materials.Contracts</c>.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>JSON rekordu kontraktu (System.Text.Json, ustawienia webowe).</summary>
    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Kanał transportu: kiedy transport przyjął wiadomość (przy brokerze — po potwierdzeniu); <c>null</c> — czeka.</summary>
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Kanał subskrybentów w procesie: kiedy wszyscy pasujący subskrybenci ją obsłużyli; <c>null</c> — czeka.</summary>
    public DateTimeOffset? HandledAt { get; set; }

    /// <summary>Kiedy wiersz został skończony, czyli dostarczony w obu kanałach; <c>null</c> — co najmniej jeden kanał czeka.</summary>
    public DateTimeOffset? SentAt { get; set; }
}
