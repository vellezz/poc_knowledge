namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Jednostka pracy kontekstu: zapis zmian agregatów razem z tym, co wynika z ich zdarzeń domenowych (outbox, dziennik, reakcje
/// innych agregatów), w jednej transakcji. Otwiera i zatwierdza ją wyłącznie potok komend (<c>TransactionBehavior</c>).
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Czy kontekst działa już w transakcji, którą otworzył ktoś inny (konsument magistrali z inboxem).</summary>
    bool HasActiveTransaction { get; }

    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    /// <summary>
    /// Zapisuje zmiany, potem przekazuje zdarzenia domenowe ich handlerom i zapisuje to, co dodały — aż żadne zdarzenie nie
    /// zostanie. Zdarzenia, które wciąż wywołują nowe po ograniczonej liczbie rund, kończą zapis wyjątkiem.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Porzuca niezapisane zmiany i śledzone agregaty (np. przed ponowieniem po przegranej współbieżności).</summary>
    void DiscardChanges();
}
