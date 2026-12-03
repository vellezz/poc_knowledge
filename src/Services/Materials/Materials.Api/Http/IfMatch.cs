using System.Diagnostics.CodeAnalysis;

namespace Materials.Api.Http;

public static class IfMatch
{
    public static bool TryParse(string? header, out byte[] rowVersion, [NotNullWhen(false)] out IResult? invalid)
    {
        rowVersion = [];
        invalid = null;
        var raw = header?.Trim() ?? "";
        if (raw.Length == 0)
        {
            invalid = TypedResults.Problem("Zapis wymaga nagłówka If-Match z rowVersion wersji.",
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
            invalid = TypedResults.Problem("Nagłówek If-Match musi zawierać rowVersion w base64.",
                statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = "invalid_if_match" });
            return false;
        }

        rowVersion = buffer[..written];
        return true;
    }
}
