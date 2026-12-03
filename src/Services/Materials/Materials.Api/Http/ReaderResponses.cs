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

    public static IResult Ok<T>(T value) => TypedResults.Json(value, Json);
}
