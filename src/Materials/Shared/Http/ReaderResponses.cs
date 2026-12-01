using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Materials.Shared.Http;

/// <summary>
/// Odpowiedzi API czytelnika: JSON camelCase bez pól <c>null</c>, polskie litery bez escapowania. Bez ETagu, 304,
/// <c>Cache-Control</c> i <c>Vary</c> — to robi BFF z własnej odpowiedzi (kontrakt BFF ↔ serwis).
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
}
