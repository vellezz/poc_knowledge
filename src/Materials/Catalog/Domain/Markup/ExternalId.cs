using System.Numerics;

namespace Materials.Catalog.Domain.Markup;

/// <summary>
/// Kodek identyfikatorów zewnętrznych (rzeczy z innych serwisów: quiz, test, ćwiczenie, narzędzie, plik z rejestru mediów):
/// GUID jako 22 znaki base62. Alfabet <c>0-9A-Za-z</c> (wartości 0–61 w tej kolejności), liczba 128-bitowa bez znaku
/// z bajtów <see cref="Guid.ToByteArray(bool, bool)"/> w kolejności big-endian, dopełniona z lewej znakiem <c>0</c>.
/// Rozróżnia wielkość liter. Jedyna implementacja kodeka w serwisie.
/// </summary>
public static class ExternalId
{
    /// <summary>Długość zapisu: tyle znaków, bo 62^22 &gt; 2^128 &gt; 62^21.</summary>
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

        // TryWriteBytes zapisuje tylko znaczące bajty (od najstarszego); dopełnienie z lewej zerami daje stałe 16 bajtów.
        Span<byte> written = stackalloc byte[17];
        value.TryWriteBytes(written, out var count, isUnsigned: true, isBigEndian: true);
        Span<byte> bytes = stackalloc byte[16];
        written[..count].CopyTo(bytes[(16 - count)..]);
        id = new Guid(bytes, bigEndian: true);
        return true;
    }
}
