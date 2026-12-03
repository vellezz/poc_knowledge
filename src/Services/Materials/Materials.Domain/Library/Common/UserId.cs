using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Common;

public readonly record struct UserId
{
    public const int MaxLength = 64;

    private UserId(string value) => Value = value;

    public string Value { get; }

    public static Result<UserId> Create(string? value)
        => value is { Length: > 0 and <= MaxLength } ? new UserId(value) : LibraryErrors.InvalidUserId;

    public static UserId FromStored(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        return new UserId(value);
    }

    public override string ToString() => Value;
}
