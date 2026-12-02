namespace Materials.Infrastructure.Persistence.Library.Repositories;

/// <summary>
/// Zapis reguły <see cref="Domain.Library.Common.LatestWins"/> dla wiersza o kluczu naturalnym (stan pozycji listy, ocena): aktualizacja
/// warunkowa, a gdy wiersza nie ma — wstawienie.
/// </summary>
internal static class LatestWinsWrite
{
    /// <param name="updateIfNotNewer">Aktualizuje wiersz, jeśli jego czas nie jest późniejszy od zdarzenia; zwraca liczbę wierszy.</param>
    /// <param name="exists">Czy wiersz istnieje.</param>
    /// <param name="insert">Dodaje wiersz do kontekstu (zapis przy <c>SaveChanges</c> zdarzenia).</param>
    /// <returns><c>true</c>, gdy zdarzenie zmieniło stan; <c>false</c>, gdy zapisany stan jest nowszy.</returns>
    public static async Task<bool> ApplyAsync(Func<Task<int>> updateIfNotNewer, Func<Task<bool>> exists, Action insert)
    {
        if (await updateIfNotNewer() > 0)
            return true;

        if (!await exists())
        {
            insert();
            return true;
        }

        // Wiersz mógł zostać zatwierdzony przez równoległe zdarzenie między aktualizacją a sprawdzeniem.
        return await updateIfNotNewer() > 0;
    }
}
