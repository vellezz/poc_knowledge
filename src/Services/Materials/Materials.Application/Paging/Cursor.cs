using System.Buffers.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Materials.Application.Paging;

/// <summary>
/// Kursor stronicowania keyset: base64url z JSON-a <c>{"k":…,"id":…}</c>, gdzie <c>k</c> to wartość klucza sortowania
/// ostatniej pozycji strony (jako tekst), a <c>id</c> rozstrzyga remisy.
/// </summary>
public static class Cursor
{
    public static string Encode(string key, Guid id)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(new Payload(key, id));
        return Base64Url.EncodeToString(json);
    }

    public static bool TryDecode(string? cursor, out string key, out Guid id)
    {
        key = string.Empty;
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(cursor) || !Base64Url.IsValid(cursor))
        {
            return false;
        }

        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(Base64Url.DecodeFromChars(cursor));
            if (payload?.Key is null)
            {
                return false;
            }

            key = payload.Key;
            id = payload.Id;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private sealed record Payload([property: JsonPropertyName("k")] string? Key, [property: JsonPropertyName("id")] Guid Id);
}
