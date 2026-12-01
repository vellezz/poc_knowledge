namespace Materials.Catalog.Domain.Common;

/// <summary>
/// Strażnik tekstów wpisów słownikowych: wartości sprawdza wcześniej walidacja komendy (błędy pól), więc tu naruszenie
/// to błąd programisty.
/// </summary>
public static class DictionaryText
{
    public static string Required(string? value, int? maxLength = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return Optional(value, maxLength)!;
    }

    public static string? Optional(string? value, int? maxLength)
    {
        if (value is not null && maxLength is { } max)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value.Length, max);
        }

        return value;
    }
}
