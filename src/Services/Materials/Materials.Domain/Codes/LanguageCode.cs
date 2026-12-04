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
            : CodeFormat.Invalid(MaxLength, field);

    public static LanguageCode FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new LanguageCode(value);
    }

    public override string ToString() => Value;
}
