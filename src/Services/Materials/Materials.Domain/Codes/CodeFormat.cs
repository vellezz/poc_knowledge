using System.Text.RegularExpressions;
using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Codes;

public static partial class CodeFormat
{
    public const int DefaultMaxLength = 64;

    public const string InvalidValue = "invalid_value";

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex Pattern();

    public static bool IsWellFormed(string? value, int maxLength = DefaultMaxLength)
        => !string.IsNullOrEmpty(value) && value.Length <= maxLength && Pattern().IsMatch(value);

    public static Failure Invalid(int maxLength = DefaultMaxLength, string field = "code")
        => Failure.Validation(ValidationError.ForField(field, InvalidValue, $"Kod musi pasować do ^[a-z0-9-]+$ i mieć najwyżej {maxLength} znaków."));
}
