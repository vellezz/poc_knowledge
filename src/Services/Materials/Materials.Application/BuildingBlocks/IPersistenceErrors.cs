using Materials.Domain.BuildingBlocks;

namespace Materials.Application.BuildingBlocks;

/// <summary>
/// Rozpoznawanie oczekiwanych skutków współbieżności zgłoszonych przez warstwę danych, bez zależności aplikacji od
/// typów dostawcy bazy. Każdy inny wyjątek ma polecieć dalej jako błąd serwisu.
/// </summary>
public interface IPersistenceErrors
{
    /// <summary>Przegrana współbieżności w dowolnym poleceniu: naruszenie indeksu unikalnego albo ofiara zakleszczenia.</summary>
    bool IsConcurrencyLoss(Exception exception);

    /// <summary>Zapis wiersza, którego znacznik współbieżności zmienił się od odczytu.</summary>
    bool IsStaleWrite(Exception exception);

    /// <summary>Naruszenie dowolnego indeksu unikalnego: wyścig, który rozstrzygnęła baza.</summary>
    bool IsUniqueViolation(Exception exception);

    /// <summary>Naruszenie indeksu, który pilnuje reguły <paramref name="rule"/>.</summary>
    bool IsUniqueViolation(Exception exception, UniqueRule rule);
}
