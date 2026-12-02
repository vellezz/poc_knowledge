using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>Porażki przegranej współbieżności zapisu, wspólne dla wszystkich komend.</summary>
public static class PersistenceConflicts
{
    public const string ConcurrencyConflictCode = "concurrency_conflict";

    /// <summary>Zapis przegrał z równoległą zmianą (wiersz zmieniony od odczytu albo wyścig o indeks unikalny) i nie zostanie ponowiony.</summary>
    public static readonly Failure ConcurrencyConflict =
        Failure.Conflict(ConcurrencyConflictCode, "Dane zmienił w międzyczasie ktoś inny. Odśwież je i spróbuj ponownie.");
}
