using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Common;

/// <summary>Kod wpisu słownika (tag, osoba, pojęcie, experience): format <see cref="CodeFormat"/> do <see cref="MaxLength"/> znaków.</summary>
public readonly record struct DictionaryCode
{
    public const int MaxLength = CodeFormat.DefaultMaxLength;

    private DictionaryCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>Kod z wejścia; zły format to błąd walidacji pola <paramref name="field"/>.</summary>
    public static Result<DictionaryCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new DictionaryCode(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    /// <summary>Wartość już zapisana (odczyt z bazy).</summary>
    public static DictionaryCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new DictionaryCode(value);
    }

    public override string ToString() => Value;
}
