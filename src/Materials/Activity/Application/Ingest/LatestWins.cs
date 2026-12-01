namespace Materials.Activity.Application.Ingest;

/// <summary>
/// Zapis „wygrywa najpóźniejszy czas klienta” dla wiersza o kluczu naturalnym (stan pozycji listy, ocena).
/// </summary>
internal static class LatestWins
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
