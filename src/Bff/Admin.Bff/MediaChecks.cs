using Admin.Bff.Clients.Media;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Admin.Bff;

// What needs the materials service and the media registry at once is joined here; the services never call each other.
public sealed class MediaChecks(IMediaApi media, ProblemDetailsFactory problems)
{
    public const string MissingMedia = "missing_media";
    public const string MediaNotReady = "media_not_ready";
    public const string MediaInUse = "media_in_use";

    private const string Ready = "ready";

    public async Task<MediaCheck> CheckAsync(IEnumerable<string?> codes, CancellationToken cancellationToken)
    {
        List<string> asked = [.. codes.OfType<string>().Distinct(StringComparer.Ordinal)];
        if (asked.Count == 0) return new MediaCheck([], []);
        var result = await media.MediaLookupAsync(new LookupRequest { Codes = asked }, cancellationToken);
        return new MediaCheck([.. result.Missing], [.. result.Found.Where(f => f.Status != Ready).Select(f => f.Code)]);
    }

    /// <summary>Why a version with these files cannot be published, or null when it can.</summary>
    public async Task<ObjectResult?> RefusePublicationAsync(HttpContext context, IEnumerable<string?> codes, CancellationToken cancellationToken)
    {
        var check = await CheckAsync(codes, cancellationToken);
        if (check.Missing.Count > 0)
            return Problem(context, StatusCodes.Status409Conflict, MissingMedia, "Wersja wskazuje pliki, których nie ma w rejestrze.", "codes", check.Missing);
        if (check.NotReady.Count > 0)
            return Problem(context, StatusCodes.Status409Conflict, MediaNotReady, "Wersja wskazuje pliki, które nie są jeszcze gotowe.", "codes", check.NotReady);
        return null;
    }

    public ObjectResult Problem(HttpContext context, int status, string code, string detail, string listName, object list)
    {
        var problem = problems.CreateProblemDetails(context, status, detail: detail);
        problem.Extensions["code"] = code;
        problem.Extensions[listName] = list;
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}

public sealed record MediaCheck(IReadOnlyList<string> Missing, IReadOnlyList<string> NotReady);
