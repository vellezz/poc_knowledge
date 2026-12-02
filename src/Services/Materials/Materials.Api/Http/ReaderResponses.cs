using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Materials.Api.Http;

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
