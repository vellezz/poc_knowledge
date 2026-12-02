namespace Materials.Domain.Markup;

/// <summary>
/// Wersje formatu treści zapisywane przy wersji materiału: składni markdownu (<see cref="FormatVersion"/>) i schematu
/// modelu bloków <c>BodyJson</c> (<see cref="SchemaVersion"/>). Procesor treści (<see cref="IMarkupProcessor"/>) produkuje
/// wynik w tych wersjach.
/// </summary>
public static class MarkupFormat
{
    public const int FormatVersion = 1;

    public const int SchemaVersion = 1;
}
