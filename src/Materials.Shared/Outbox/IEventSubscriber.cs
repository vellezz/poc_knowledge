namespace Materials.Shared.Outbox;

/// <summary>
/// Odbiorca zdarzeń w tym samym procesie (np. indeksowanie wyszukiwania). Wywoływany po transporcie, w zakresie DI
/// przebiegu dispatchera, więc może zależeć od usług zakresowych.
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
