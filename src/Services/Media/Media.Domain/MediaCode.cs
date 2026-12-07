using System.Numerics;

namespace Media.Domain;

/// <summary>The code of a file: its GUID v7 written as 22 base62 characters (materials-domain.md, the rule for media identifiers).</summary>
public readonly record struct MediaCode
{
    public const int Length = 22;

    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const int Base = 62;

    private MediaCode(Guid id, string value)
    {
        Id = id;
        Value = value;
    }

    public Guid Id { get; }

    public string Value { get; }

    public static MediaCode New() => FromId(Guid.CreateVersion7());

    public static MediaCode FromId(Guid id) => new(id, Format(id));

    public static bool TryParse(string? text, out MediaCode code)
    {
        code = default;
        if (text is not { Length: Length }) return false;

        var value = BigInteger.Zero;
        foreach (var c in text)
        {
            var digit = Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (digit < 0) return false;
            value = value * Base + digit;
        }

        if (value.GetBitLength() > 128) return false;

        Span<byte> written = stackalloc byte[17];
        value.TryWriteBytes(written, out var count, isUnsigned: true, isBigEndian: true);
        Span<byte> bytes = stackalloc byte[16];
        written[..count].CopyTo(bytes[(16 - count)..]);
        code = new MediaCode(new Guid(bytes, bigEndian: true), text);
        return true;
    }

    public override string ToString() => Value;

    private static string Format(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes, bigEndian: true, out _);
        var value = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);

        Span<char> chars = stackalloc char[Length];
        for (var i = Length - 1; i >= 0; i--)
        {
            value = BigInteger.DivRem(value, Base, out var digit);
            chars[i] = Alphabet[(int)digit];
        }

        return new string(chars);
    }
}
