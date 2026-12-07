using System.Text.RegularExpressions;
using Media.Domain.BuildingBlocks;

namespace Media.Domain;

/// <summary>A language code in the format of the materials service; the registry does not check the dictionary of languages.</summary>
public readonly partial record struct LanguageCode
{
    public const int MaxLength = 10;

    private LanguageCode(string value) => Value = value;

    public string Value { get; }

    public static Result<LanguageCode> Create(string? value, string field = "language")
        => !string.IsNullOrEmpty(value) && value.Length <= MaxLength && Pattern().IsMatch(value)
            ? new LanguageCode(value)
            : Failure.Validation(ValidationError.ForField(field, MediaErrorCodes.InvalidValue,
                $"Kod języka musi pasować do ^[a-z0-9-]+$ i mieć najwyżej {MaxLength} znaków."));

    public static LanguageCode FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new LanguageCode(value);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex Pattern();
}
