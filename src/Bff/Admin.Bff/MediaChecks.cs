using Admin.Bff.Clients.Media;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Admin.Bff;

// What needs the materials service and the media registry at once is joined here; the services never call each other.
public sealed class MediaChecks(IMediaApi media, ProblemDetailsFactory problems)
{
    public const string MissingMedia = "missing_media";
    public const string MediaInUse = "media_in_use";

    public async Task<IReadOnlyList<string>> MissingAsync(IEnumerable<string?> codes, CancellationToken cancellationToken)
    {
        List<string> asked = [.. codes.OfType<string>().Distinct(StringComparer.Ordinal)];
        if (asked.Count == 0) return [];
        var result = await media.MediaLookupAsync(new LookupRequest { Codes = asked }, cancellationToken);
        return [.. result.Missing];
    }

    public ObjectResult Problem(HttpContext context, int status, string code, string detail, string listName, object list)
    {
        var problem = problems.CreateProblemDetails(context, status, detail: detail);
        problem.Extensions["code"] = code;
        problem.Extensions[listName] = list;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
