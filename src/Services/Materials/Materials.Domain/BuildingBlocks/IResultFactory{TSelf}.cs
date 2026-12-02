namespace Materials.Domain.BuildingBlocks;

/// <summary>
/// Wynik, który da się zbudować z porażki bez znajomości typu wartości — tego potrzebują zachowania potoku
/// (autoryzacja, walidacja, transakcja), żeby zwrócić porażkę w typie odpowiedzi przypadku użycia.
/// </summary>
public interface IResultFactory<TSelf>
    where TSelf : IResultFactory<TSelf>
{
    static abstract TSelf FromFailure(Failure failure);
}
