using System.Text.RegularExpressions;
using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Languages;

/// <summary>
/// Kolacja języka: nazwa kolacji SQL Servera (<c>^[A-Za-z0-9_]+$</c>, do <see cref="MaxLength"/> znaków), według której
/// zapytania sortują tytuły w tym języku. Jej istnienie w serwerze sprawdza <see cref="ILanguageRepository.CollationExistsAsync"/>.
/// </summary>
public readonly partial record struct Collation
{
    public const int MaxLength = 128;

    private Collation(string value) => Value = value;

    public string Value { get; }

    [GeneratedRegex("^[A-Za-z0-9_]+$")]
    private static partial Regex Pattern();

    public static Result<Collation> Create(string? value, string field = "collation")
        => !string.IsNullOrEmpty(value) && value.Length <= MaxLength && Pattern().IsMatch(value)
            ? new Collation(value)
            : Failure.Validation(ValidationError.ForField(field, CatalogErrorCodes.InvalidValue, "Kolacja musi pasować do ^[A-Za-z0-9_]+$."));

    /// <summary>Wartość już zapisana (odczyt z bazy).</summary>
    public static Collation FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new Collation(value);
    }

    public override string ToString() => Value;
}
