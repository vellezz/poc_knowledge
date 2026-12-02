using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Codes;

public readonly record struct LanguageCode
{
    public const int MaxLength = 10;

    private LanguageCode(string value) => Value = value;

    public string Value { get; }

    public static Result<LanguageCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new LanguageCode(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    public static LanguageCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return new LanguageCode(value);
    }

    public override string ToString() => Value;
}
