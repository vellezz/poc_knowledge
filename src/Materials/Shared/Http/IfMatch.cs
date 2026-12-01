using Microsoft.Net.Http.Headers;

namespace Materials.Shared.Http;

/// <summary>
/// Nagłówek <c>If-Match</c> z <c>rowVersion</c> wersji w base64, z cudzysłowami ETag albo bez.
/// Brak to 428, nieczytelna wartość to 400.
/// </summary>
public static class IfMatch
{
    public static bool TryRead(HttpRequest request, out byte[] rowVersion, out IResult? problem)
    {
        rowVersion = [];
        problem = null;
        var raw = request.Headers[HeaderNames.IfMatch].ToString().Trim();
        if (raw.Length == 0)
        {
            problem = ApiProblems.Problem(StatusCodes.Status428PreconditionRequired, ApiProblems.IfMatchRequired,
                "Zapis wymaga nagłówka If-Match z rowVersion wersji.");
            return false;
        }

        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            raw = raw[1..^1];
        }

        var buffer = new byte[raw.Length];
        if (raw.Length == 0 || !Convert.TryFromBase64String(raw, buffer, out var written))
        {
            problem = ApiProblems.Problem(StatusCodes.Status400BadRequest, ApiProblems.InvalidIfMatch,
                "Nagłówek If-Match musi zawierać rowVersion w base64.");
            return false;
        }

        rowVersion = buffer[..written];
        return true;
    }

    /// <summary>Wartość nagłówka <c>ETag</c> dla <c>rowVersion</c>.</summary>
    public static string ETag(byte[] rowVersion) => $"\"{Convert.ToBase64String(rowVersion)}\"";
}
