namespace Materials.Infrastructure.Outbox;

/// <summary>
/// Odbiorca zdarzeń w tym samym procesie (np. indeksowanie wyszukiwania). Wywoływany w kanale subskrybentów outboxa
/// (<see cref="OutboxChannel.Subscribers"/>), niezależnym od transportu (brokera), poza transakcją outboxa, we własnym zakresie
/// DI tworzonym dla każdej wiadomości: ma własne instancje DbContextów i połączenia, więc jego zmiany nie mieszają się
/// z oznaczaniem wiadomości jako dostarczonych (zapisuje i odczytuje zatwierdzone dane).
/// </summary>
/// <remarks>
/// Dostarczanie jest „co najmniej raz”, w kolejności wiadomości źródła: gdy subskrybent zawiedzie, wiadomość (dla wszystkich
/// pasujących subskrybentów) i późniejsze z tego źródła czekają w kanale subskrybentów i są ponawiane; transport ich nie
/// powtarza. Implementacje MUSZĄ być idempotentne.
/// </remarks>
public interface IEventSubscriber
{
    bool Handles(Type messageType);

    Task HandleAsync(object message, CancellationToken ct);
}
