using System.Security.Cryptography;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Bff.Experience.Shared.Http;

/// <summary>
/// ETag szczegółów materiału i kursu liczony z <b>własnej</b> odpowiedzi BFF-a (przeniesione z dawnego
/// <c>ReaderResponses.WithETag</c> serwisu, commit <c>b7ee04d</c>): silny tag = pierwsze 16 bajtów SHA-256 ciała,
/// hex małymi literami w cudzysłowie; <c>If-None-Match</c> porównywany słabo (RFC 9110: <c>W/"x"</c> pasuje do
/// <c>"x"</c>), <c>*</c> pasuje zawsze. Odpowiedź 200 i 304 niesie <c>Cache-Control: private, no-cache</c> (klient musi
/// pytać o aktualność) i <see cref="Vary"/>.
/// </summary>
public static class ReaderETag
{
    public const string CacheControl = "private, no-cache";

    /// <summary>
    /// Od czego zależy odpowiedź BFF-a: język z <c>Accept-Language</c> i token z <c>Authorization</c> (od zakresów tokenu
    /// zależy, czy serwis odpowie treścią). Experience nie jest wymienione — to stała tego BFF-a, nie część żądania.
    /// </summary>
    public const string Vary = "Accept-Language, Authorization";

    public static string Compute(ReadOnlySpan<byte> body) => $"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"";

    public static bool Matches(StringValues ifNoneMatch, string etag)
    {
        if (ifNoneMatch.Count == 0 || !EntityTagHeaderValue.TryParseList(ifNoneMatch, out var tags))
        {
            return false;
        }

        return tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Tag.Equals(etag, StringComparison.Ordinal));
    }
}
