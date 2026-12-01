using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Net.Http.Headers;

namespace Materials.Shared.Http;

/// <summary>
/// Odpowiedzi API czytelnika: JSON camelCase bez pól <c>null</c>, polskie litery bez escapowania. Szczegóły
/// (materiał, kurs) mają silny ETag z serializowanej odpowiedzi i odpowiadają 304 na pasujące <c>If-None-Match</c>.
/// </summary>
public static class ReaderResponses
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // JSON dla aplikacji, nie do osadzania w HTML
    };

    private const string ContentType = "application/json";

    public static IResult Ok<T>(T value) => Results.Bytes(JsonSerializer.SerializeToUtf8Bytes(value, Json), ContentType);

    /// <summary>
    /// 200 z ETagiem (pierwsze 16 bajtów SHA-256 ciała, hex w cudzysłowie) albo 304 bez ciała, gdy <c>If-None-Match</c>
    /// zawiera ten tag lub <c>*</c>. Obie odpowiedzi: <c>Cache-Control: private, no-cache</c> (klient musi pytać
    /// o aktualność) i <c>Vary: Accept-Language, Authorization</c> (treść zależy od języka i experience z tokenu).
    /// </summary>
    public static IResult WithETag<T>(HttpContext http, T value)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        var etag = $"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"";

        var headers = http.Response.Headers;
        headers.ETag = etag;
        headers.CacheControl = "private, no-cache";
        headers.Vary = "Accept-Language, Authorization";

        return Matches(http.Request.Headers.IfNoneMatch, etag)
            ? Results.StatusCode(StatusCodes.Status304NotModified)
            : Results.Bytes(body, ContentType);
    }

    /// <summary><c>If-None-Match</c> używa porównania słabego (RFC 9110): <c>W/"x"</c> pasuje do <c>"x"</c>.</summary>
    private static bool Matches(Microsoft.Extensions.Primitives.StringValues ifNoneMatch, string etag)
    {
        if (ifNoneMatch.Count == 0 || !EntityTagHeaderValue.TryParseList(ifNoneMatch, out var tags))
        {
            return false;
        }

        return tags.Any(t => t.Equals(EntityTagHeaderValue.Any) || t.Tag.Equals(etag, StringComparison.Ordinal));
    }
}
