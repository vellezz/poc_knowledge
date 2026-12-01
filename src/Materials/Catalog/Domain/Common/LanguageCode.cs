using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Common;

/// <summary>Kod języka ze słownika języków (np. <c>pl</c>); linia wersji to rodzic + język.</summary>
public readonly record struct LanguageCode
{
    public const int MaxLength = 10;

    private LanguageCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>Kod nowego wpisu słownika języków; zły format to błąd walidacji pola <paramref name="field"/>.</summary>
    public static Result<LanguageCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new LanguageCode(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    /// <summary>Kod potwierdzony w słowniku albo już zapisany w wersji.</summary>
    public static LanguageCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return new LanguageCode(value);
    }

    public override string ToString() => Value;
}
