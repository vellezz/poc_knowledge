using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Codes;

public readonly record struct DictionaryCode
{
    public const int MaxLength = CodeFormat.DefaultMaxLength;

    private DictionaryCode(string value) => Value = value;

    public string Value { get; }

    public static Result<DictionaryCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new DictionaryCode(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    public static DictionaryCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new DictionaryCode(value);
    }

    public static explicit operator string(DictionaryCode code) => code.Value;

    public override string ToString() => Value;
}
