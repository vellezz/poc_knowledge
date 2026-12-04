using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Domain.Common;

public readonly record struct Slug
{
    public const int MaxLength = 200;

    private Slug(string value) => Value = value;

    public string Value { get; }

    public static Result<Slug> Create(string? value, string field = "slug")
        => CodeFormat.IsWellFormed(value, MaxLength)
            ? new Slug(value!)
            : CodeFormat.Invalid(MaxLength, field);

    public static Slug FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new Slug(value);
    }

    public static explicit operator string(Slug slug) => slug.Value;

    public override string ToString() => Value;
}
