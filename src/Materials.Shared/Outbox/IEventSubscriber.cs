namespace Materials.Shared.Outbox;

/// <summary>
/// Odbiorca zdarzeń w tym samym procesie (np. indeksowanie wyszukiwania). Wywoływany po transporcie, poza transakcją
/// outboxa, we własnym zakresie DI tworzonym dla każdej wiadomości: ma własne instancje DbContextów i połączenia, więc
/// jego zmiany nie mieszają się z oznaczaniem wiadomości jako wysłanych (zapisuje i odczytuje zatwierdzone dane).
/// </summary>
/// <remarks>
/// Dostarczanie jest „co najmniej raz”: gdy subskrybent zawiedzie po przyjęciu wiadomości przez transport, cała wiadomość
/// (transport i subskrybenci) jest ponawiana w następnym przebiegu. Implementacje MUSZĄ być idempotentne.
/// </remarks>
public interface IEventSubscriber
{
    bool Handles(Type messageType);

    Task HandleAsync(object message, CancellationToken ct);
}
