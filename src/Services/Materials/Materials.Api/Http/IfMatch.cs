using Microsoft.Net.Http.Headers;

namespace Materials.Api.Http;

public static class IfMatch
{
    private static readonly object ItemKey = new();

    public static bool TryRead(HttpRequest request, out byte[] rowVersion, out IResult? problem)
    {
        rowVersion = [];
        problem = null;
        var raw = request.Headers[HeaderNames.IfMatch].ToString().Trim();
        if (raw.Length == 0)
        {
            problem = TypedResults.Problem("Zapis wymaga nagłówka If-Match z rowVersion wersji.",
                statusCode: StatusCodes.Status428PreconditionRequired, extensions: new Dictionary<string, object?> { ["code"] = "if_match_required" });
            return false;
        }

        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            raw = raw[1..^1];
        }

        var buffer = new byte[raw.Length];
        if (raw.Length == 0 || !Convert.TryFromBase64String(raw, buffer, out var written))
        {
            problem = TypedResults.Problem("Nagłówek If-Match musi zawierać rowVersion w base64.",
                statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = "invalid_if_match" });
            return false;
        }

        rowVersion = buffer[..written];
        return true;
    }

    public static IResult? TryEstablish(HttpContext http)
    {
        if (!TryRead(http.Request, out var rowVersion, out var problem))
        {
            return problem;
        }

        http.Items[ItemKey] = rowVersion;
        return null;
    }

    public static byte[] RowVersion(HttpContext http)
        => http.Items[ItemKey] as byte[]
           ?? throw new InvalidOperationException("Akcja zapisu bez filtra RequiresIfMatch.");

    public static string ETag(byte[] rowVersion) => $"\"{Convert.ToBase64String(rowVersion)}\"";
}
