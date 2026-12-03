using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Codes;

public readonly record struct ExperienceCode
{
    public const int MaxLength = CodeFormat.DefaultMaxLength;

    private ExperienceCode(string value) => Value = value;

    public string Value { get; }

    public static Result<ExperienceCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new ExperienceCode(value!)
            : CodeFormat.Invalid(MaxLength, field);

    public static ExperienceCode FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new ExperienceCode(value);
    }

    public override string ToString() => Value;
}
