namespace Materials.Infrastructure.Outbox;

/// <summary>Kanał dostarczania wiadomości outboxa; każdy ma własny stan w wierszu i własną kolejkę zaległości.</summary>
public enum OutboxChannel
{
    /// <summary>Subskrybenci w procesie (<see cref="IEventSubscriber"/>); stan: <see cref="OutboxMessage.HandledAt"/>.</summary>
    Subscribers,

    /// <summary>Transport poza proces (<see cref="IEventTransport"/>, np. broker); stan: <see cref="OutboxMessage.PublishedAt"/>.</summary>
    Transport,
}

/// <summary>
/// Jedna tabela outboxa (np. modułu). Dispatcher nie zna modułów: dostaje wszystkie zarejestrowane źródła.
/// Kolejne źródło dodaje jedno wywołanie <see cref="OutboxSourceExtensions.AddEfOutboxSource{TContext}"/>.
/// </summary>
public interface IOutboxSource
{
    /// <summary>Nazwa do logów.</summary>
    string Name { get; }

    /// <summary>
    /// Przetwarza jedną partię kanału <paramref name="channel"/> (naraz tylko jeden dispatcher na źródło; gdy inny pracuje,
    /// wynik jest pusty): pobiera najstarsze wiadomości czekające w tym kanale (blokując wiersze), dostarcza je po kolei przez
    /// <paramref name="deliver"/> i oznacza dostarczone w tym kanale; wiersz dostarczony już w drugim kanale staje się
    /// skończony (<see cref="OutboxMessage.SentAt"/>). Pierwszy błąd dostarczenia kończy partię: ta wiadomość i późniejsze
    /// czekają w tym kanale, wcześniejsze zachowują swój znacznik. Drugi kanał nie jest dotykany.
    /// </summary>
    Task<OutboxBatchResult> DispatchBatchAsync(
        OutboxChannel channel, int batchSize, Func<OutboxMessage, CancellationToken, Task> deliver, CancellationToken ct);
}

/// <summary>
/// Wynik partii kanału: liczba dostarczonych w tym kanale, liczba wierszy, które przez to stały się skończone (oba kanały),
/// oraz (opcjonalnie) wiadomość, której dostarczenie zawiodło.
/// </summary>
public sealed record OutboxBatchResult(int Delivered, int Completed = 0, OutboxFailure? Failure = null);

/// <summary>Opis nieudanego dostarczenia; celowo bez treści wiadomości.</summary>
public sealed record OutboxFailure(Guid MessageId, string Type, Exception Exception);
