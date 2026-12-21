namespace Materials.Api.Responses;

/// <summary>Wynik trwałego usunięcia pozycji z kosza.</summary>
/// <param name="Removed">Ile pozycji usunięto.</param>
/// <param name="Kept">Ile materiałów zostało, bo są lekcjami kursów (dla kursów zawsze 0).</param>
/// <param name="Courses">Tytuły kursów, które trzymają pozostawione materiały.</param>
public sealed record PurgedBinResponse(int Removed, int Kept, IReadOnlyList<string> Courses);
