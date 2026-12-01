namespace Materials.Catalog.Domain.Common;

/// <summary>Numer wersji w linii języka: kolejne liczby od 1; nowa wersja dostaje numer o jeden większy od najwyższego.</summary>
public readonly record struct VersionNo
{
    private VersionNo(int value) => Value = value;

    public int Value { get; }

    public static VersionNo First { get; } = new(1);

    /// <summary>Numer następny po najwyższym w linii (pierwszy, gdy linia jest pusta).</summary>
    public static VersionNo After(VersionNo? highest) => highest is { } h ? new VersionNo(h.Value + 1) : First;

    public static VersionNo FromTrusted(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        return new VersionNo(value);
    }

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
