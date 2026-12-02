namespace Materials.Domain.Common;

public readonly record struct VersionNo
{
    private VersionNo(int value) => Value = value;

    public int Value { get; }

    public static VersionNo First { get; } = new(1);

    public static VersionNo After(VersionNo? highest) => highest is { } h ? new VersionNo(h.Value + 1) : First;

    public static VersionNo FromTrusted(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        return new VersionNo(value);
    }

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
