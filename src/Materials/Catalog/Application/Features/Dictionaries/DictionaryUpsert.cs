using Materials.Catalog.Application.Common;
using Materials.Shared.Application;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>
/// „Utwórz albo nadpisz” wpisu słownika odporne na wyścig: gdy równoległe żądanie wstawiło ten sam klucz między odczytem
/// a zapisem (naruszenie indeksu unikalnego) albo zapis padł ofiarą zakleszczenia, zmiany są porzucane i próba jest
/// powtarzana raz (rekord już istnieje, więc staje się aktualizacją). Druga porażka to 409.
/// </summary>
internal static class DictionaryUpsert
{
    /// <param name="attempt">Wczytuje albo tworzy wpis i zmienia go; zwraca wynik do oddania po udanym zapisie.</param>
    public static async Task<Result<T>> WithRetryAsync<T>(
        ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, Func<Task<Func<T>>> attempt, CancellationToken ct)
    {
        for (var retry = 0; ; retry++)
        {
            var result = await attempt();
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                return result();
            }
            catch (Exception exception) when (persistence.IsConcurrencyLoss(exception))
            {
                unitOfWork.DiscardChanges();
                if (retry >= 1)
                {
                    return Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Ten sam wpis zmienia równolegle ktoś inny. Spróbuj ponownie.");
                }
            }
        }
    }
}
