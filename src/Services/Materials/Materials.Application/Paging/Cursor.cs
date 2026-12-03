using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace Materials.Application.Paging;

// The cursor is the sort key of the last row, as JSON in base64url. A key from another list or of an older shape
// does not fill the constructor of the expected key, so it is refused instead of being read as a different position.
public static class Cursor
{
    private static readonly JsonSerializerOptions Json = new() { RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true };

    public static string Encode<TKey>(TKey key)
    {
        return Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(key, Json));
    }

    public static bool TryDecode<TKey>(string cursor, [NotNullWhen(true)] out TKey? key)
    {
        key = default;
        if (!Base64Url.IsValid(cursor)) return false;
        try
        {
            key = JsonSerializer.Deserialize<TKey>(Base64Url.DecodeFromChars(cursor), Json);
            return key is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
