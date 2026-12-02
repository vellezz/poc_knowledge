namespace Materials.Domain.Library.Common;

public readonly record struct UserId(string Value)
{
    public const int MaxLength = 64;

    public static bool IsWellFormed(string? value) => value is { Length: > 0 and <= MaxLength };

    public static UserId From(string value) => new(value ?? throw new ArgumentNullException(nameof(value)));

    public override string ToString() => Value;
}
