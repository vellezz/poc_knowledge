namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Jednostka pracy kontekstu: zapis zmian agregatów razem z wierszami wynikającymi z ich zdarzeń domenowych (outbox,
/// dziennik) w jednym <c>SaveChanges</c>, oraz jawna transakcja tam, gdzie przypadek użycia zajmuje wiersze w ustalonej kolejności.
/// </summary>
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);

    /// <summary>Porzuca niezapisane zmiany (np. przed ponowieniem próby po przegranej współbieżności).</summary>
    void DiscardChanges();
}
