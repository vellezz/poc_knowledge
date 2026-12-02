namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Jednostka pracy kontekstu: zapis zmian agregatów razem z wierszami wynikającymi z ich zdarzeń domenowych (outbox, dziennik)
/// w jednym <c>SaveChanges</c>. Transakcję otwiera i zatwierdza wyłącznie potok komend (<c>TransactionBehavior</c>).
/// </summary>
public interface IUnitOfWork
{
    /// <summary>Czy kontekst działa już w transakcji, którą otworzył ktoś inny (konsument magistrali z inboxem).</summary>
    bool HasActiveTransaction { get; }

    /// <summary>Własna transakcja zaczyna się na czystym stanie (komenda czyta agregaty od nowa); w cudzej — udział w niej.</summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    /// <summary>
    /// Przekazuje zdarzenia domenowe agregatów ich handlerom, potem zapisuje wszystko jednym <c>SaveChanges</c>. Handler, który
    /// podniósłby kolejne zdarzenie, kończy zapis wyjątkiem (zdarzenia zagnieżdżone nie są przekazywane).
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Porzuca niezapisane zmiany i śledzone agregaty (np. przed ponowieniem po przegranej współbieżności).</summary>
    void DiscardChanges();
}
