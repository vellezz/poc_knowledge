namespace Materials.Catalog.Application.Search;

/// <summary>
/// Zapytanie: tekst, język (indeks), experience czytelnika (zawsze w filtrze) i filtry opcjonalne. Wartości filtrów
/// trafiają do silnika jako cytowane literały. <see cref="SuggestOnly"/> przeszukuje tylko tytuły (podpowiedzi).
/// </summary>
public sealed record SearchQuery(string Text, string Language, string Experience, string? Type, string? Tag,
    string? Level, string? AgeBand, int Limit, int Offset, bool SuggestOnly);
