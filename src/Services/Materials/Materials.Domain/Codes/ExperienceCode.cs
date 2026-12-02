using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Codes;

/// <summary>
/// Code of an experience dictionary entry (e.g. <c>mental</c>). A type of its own, not <see cref="DictionaryCode"/>, so an
/// experience cannot be passed where a language or a tag is expected. Equality is ordinal.
/// </summary>
public readonly record struct ExperienceCode
{
    public const int MaxLength = CodeFormat.DefaultMaxLength;

    private ExperienceCode(string value) => Value = value;

    public string Value { get; }

    /// <summary>Code from input; a malformed one is a validation error of <paramref name="field"/>.</summary>
    public static Result<ExperienceCode> Create(string? value, string field = "code")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new ExperienceCode(value!)
            : Failure.Validation(CodeFormat.Violation(field, MaxLength));

    /// <summary>A value already stored (read from the database).</summary>
    public static ExperienceCode FromTrusted(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new ExperienceCode(value);
    }

    public override string ToString() => Value;
}
