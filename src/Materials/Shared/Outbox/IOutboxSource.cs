namespace Materials.Shared.Outbox;

/// <summary>
/// Jedna tabela outboxa (np. modułu). Dispatcher nie zna modułów: dostaje wszystkie zarejestrowane źródła.
/// Kolejne źródło dodaje jedno wywołanie <see cref="OutboxSourceExtensions.AddEfOutboxSource{TContext}"/>.
/// </summary>
public interface IOutboxSource
{
    /// <summary>Nazwa do logów.</summary>
    string Name { get; }

    /// <summary>
    /// Przetwarza jedną partię (naraz tylko jeden dispatcher na źródło; gdy inny pracuje, wynik jest pusty): pobiera
    /// najstarsze niewysłane wiadomości (blokując wiersze), dostarcza je po kolei przez
    /// <paramref name="deliver"/> i oznacza dostarczone jako wysłane. Pierwszy błąd dostarczenia kończy partię:
    /// ta wiadomość i późniejsze zostają niewysłane, wcześniejsze zachowują <see cref="OutboxMessage.SentAt"/>.
    /// </summary>
    Task<OutboxBatchResult> DispatchBatchAsync(int batchSize, Func<OutboxMessage, CancellationToken, Task> deliver, CancellationToken ct);
}

/// <summary>Wynik partii: liczba dostarczonych oraz (opcjonalnie) wiadomość, której dostarczenie zawiodło.</summary>
public sealed record OutboxBatchResult(int Delivered, OutboxFailure? Failure = null);

/// <summary>Opis nieudanego dostarczenia; celowo bez treści wiadomości.</summary>
public sealed record OutboxFailure(Guid MessageId, string Type, Exception Exception);
