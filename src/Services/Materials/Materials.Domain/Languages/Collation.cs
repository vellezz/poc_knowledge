using System.Text.RegularExpressions;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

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

    /// <summary>Opis reguły formatu (komunikat błędu walidacji).</summary>
    public const string FormatRule = "Kolacja musi pasować do ^[A-Za-z0-9_]+$.";

    public static bool IsWellFormed(string? value) => !string.IsNullOrEmpty(value) && value.Length <= MaxLength && Pattern().IsMatch(value);

    public static Result<Collation> Create(string? value, string field = "collation")
        => IsWellFormed(value)
            ? new Collation(value!)
            : Failure.Validation(ValidationError.ForField(field, CatalogErrorCodes.InvalidValue, FormatRule));

    /// <summary>Wartość już zapisana (odczyt z bazy).</summary>
    public static Collation FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new Collation(value);
    }

    public override string ToString() => Value;
}
