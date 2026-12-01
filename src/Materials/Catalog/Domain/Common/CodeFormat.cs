using System.Text.RegularExpressions;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Common;

/// <summary>Kod własny katalogu (slug, tag, osoba, pojęcie, experience, język): <c>^[a-z0-9-]+$</c> i limit długości.</summary>
public static partial class CodeFormat
{
    public const int DefaultMaxLength = 64;

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex Pattern();

    public static bool IsWellFormed(string? value, int maxLength = DefaultMaxLength)
        => !string.IsNullOrEmpty(value) && value.Length <= maxLength && Pattern().IsMatch(value);

    /// <summary>Błąd pola <paramref name="field"/> z kodem, który nie spełnia formatu albo limitu.</summary>
    public static ValidationError Violation(string field, int maxLength = DefaultMaxLength)
        => ValidationError.ForField(field, CatalogErrorCodes.InvalidValue,
            $"Kod musi pasować do ^[a-z0-9-]+$ i mieć najwyżej {maxLength} znaków.");
}
