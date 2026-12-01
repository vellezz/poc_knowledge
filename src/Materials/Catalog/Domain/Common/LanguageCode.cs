namespace Materials.Catalog.Domain.Common;

/// <summary>Kod języka ze słownika języków (np. <c>pl</c>); linia wersji to rodzic + język.</summary>
public readonly record struct LanguageCode
{
    public const int MaxLength = 10;

    private LanguageCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>Kod potwierdzony w słowniku albo już zapisany w wersji.</summary>
    public static LanguageCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return new LanguageCode(value);
    }

    public override string ToString() => Value;
}
