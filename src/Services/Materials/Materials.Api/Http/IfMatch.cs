using System.Diagnostics.CodeAnalysis;
using Materials.Application.Editorial;

namespace Materials.Api.Http;

public static class IfMatch
{
    public static bool TryParse(string? header, out long rowVersion, [NotNullWhen(false)] out IResult? invalid)
    {
        rowVersion = 0;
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

        if (!RowVersionText.TryParse(raw, out rowVersion))
        {
            invalid = TypedResults.Problem("Nagłówek If-Match musi zawierać rowVersion w base64.",
                statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = "invalid_if_match" });
            return false;
        }

        return true;
    }
}
