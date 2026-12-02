namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Rozpoznawanie oczekiwanych skutków współbieżności zgłoszonych przez warstwę danych, bez zależności aplikacji od
/// typów dostawcy bazy. Każdy inny wyjątek ma polecieć dalej jako błąd serwisu.
/// </summary>
public interface IPersistenceErrors
{
    /// <summary>Zapis wiersza, którego znacznik współbieżności zmienił się od odczytu.</summary>
    bool IsStaleWrite(Exception exception);

    /// <summary>Naruszenie dowolnego indeksu unikalnego: wyścig, który rozstrzygnęła baza (ponowione wykonanie widzi zwycięzcę).</summary>
    bool IsUniqueViolation(Exception exception);

    /// <summary>Baza wybrała transakcję jako ofiarę zakleszczenia i ją wycofała.</summary>
    bool IsDeadlockVictim(Exception exception);
}
