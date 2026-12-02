using System.Numerics;

namespace Materials.Domain.Markup;

public static class ExternalId
{
    public const int Length = 22;

    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const int Base = 62;

    public static string Format(Guid id)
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

    public static bool TryParse(string? text, out Guid id)
    {
        id = Guid.Empty;
        if (text is not { Length: Length })
        {
            return false;
        }

        var value = BigInteger.Zero;
        foreach (var c in text)
        {
            var digit = Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (digit < 0)
            {
                return false;
            }

            value = value * Base + digit;
        }

        if (value.GetBitLength() > 128)
        {
            return false;
        }

        Span<byte> written = stackalloc byte[17];
        value.TryWriteBytes(written, out var count, isUnsigned: true, isBigEndian: true);
        Span<byte> bytes = stackalloc byte[16];
        written[..count].CopyTo(bytes[(16 - count)..]);
        id = new Guid(bytes, bigEndian: true);
        return true;
    }
}
