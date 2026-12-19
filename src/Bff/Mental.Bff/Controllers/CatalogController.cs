using System.Net.Mime;
using System.Security.Cryptography;
using System.Text.Json;
using Mental.Bff.Clients.Materials;
using Mental.Bff.Clients.Media;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Mental.Bff.Controllers;

[ApiController]
[Route("v1/materials")]
public sealed class CatalogController(IMaterialsApi materials, IMediaApi media, IOptions<JsonOptions> json, IOptions<PublicAddressOptions> address)
    : ControllerBase
{
    private const string View = "view";
    private const string Download = "download";

    [HttpGet("contents")]
    [ProducesResponseType<PageOfContentSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfContentSummary> ListContents(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? type, [FromQuery] string? tag,
        [FromQuery] string? level, [FromQuery] string? ageBand, [FromQuery] string? sort, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.CatalogContentsListAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), type, tag, level, ageBand, sort, cursor, limit, cancellationToken);
    }

    [HttpGet("contents/{contentId:guid}")]
    [ProducesResponseType<ReadingContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> GetContent(
        Guid contentId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        var detail = await materials.CatalogContentsGetAsync(contentId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
        return JsonWithETag(detail);
    }

    [HttpPost("contents/batch")]
    [ProducesResponseType<ICollection<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ICollection<ContentSummary>> Batch(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromBody] ContentBatchRequest body,
        CancellationToken cancellationToken)
    {
        return materials.CatalogContentsBatchAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), body, cancellationToken);
    }

    [HttpGet("contents/{contentId:guid}/media")]
    [ProducesResponseType<ResolveResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ResolveResult> ContentMedia(
        Guid contentId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        var detail = await materials.CatalogContentsGetAsync(contentId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
        return await ResolveAsync([.. detail.MediaCodes, .. detail.Persons.Select(p => p.PhotoMediaCode)], detail.Summary.Language, View, cancellationToken);
    }

    [HttpGet("contents/{contentId:guid}/offline")]
    [ProducesResponseType<ReaderOfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ReaderOfflinePackage> Offline(
        Guid contentId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        var package = await materials.CatalogContentsOfflineAsync(contentId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
        var addresses = await ResolveAsync([.. package.MediaCodes, .. package.Content.Persons.Select(p => p.PhotoMediaCode)],
            package.Content.Summary.Language, Download, cancellationToken);
        return new ReaderOfflinePackage(package.Content, package.MediaCodes, package.SizeBytes, addresses);
    }

    [HttpGet("courses")]
    [ProducesResponseType<PageOfCourseSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfCourseSummary> ListCourses(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? tag, [FromQuery] string? level,
        [FromQuery] string? ageBand, [FromQuery] string? sort, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return materials.CatalogCoursesListAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), tag, level, ageBand, sort, cursor, limit, cancellationToken);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<ReadingCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> GetCourse(
        Guid courseId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        var detail = await materials.CatalogCoursesGetAsync(courseId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
        return JsonWithETag(detail);
    }

    [HttpGet("courses/{courseId:guid}/media")]
    [ProducesResponseType<ResolveResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<ResolveResult> CourseMedia(
        Guid courseId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        var detail = await materials.CatalogCoursesGetAsync(courseId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
        return await ResolveAsync(detail.MediaCodes, detail.Summary.Language, View, cancellationToken);
    }

    [HttpGet("references")]
    [ProducesResponseType<PageOfContentSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfContentSummary> References(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? kind, [FromQuery] string? code,
        [FromQuery] string? role, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.CatalogReferencesFindAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), kind, code, role, cursor, limit, cancellationToken);
    }

    [HttpGet("search")]
    [ProducesResponseType<PageOfSearchItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfSearchItem> Search(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? q, [FromQuery] string? kind,
        [FromQuery] string? type, [FromQuery] string? tag, [FromQuery] string? level, [FromQuery] string? ageBand,
        [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.CatalogSearchSearchAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), q, kind, type, tag, level, ageBand, cursor, limit, cancellationToken);
    }

    [HttpGet("search/suggest")]
    [ProducesResponseType<ICollection<Suggestion>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ICollection<Suggestion>> Suggest(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? q, CancellationToken cancellationToken)
    {
        return materials.CatalogSearchSuggestAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), q, cancellationToken);
    }

    [HttpGet("sync")]
    [ProducesResponseType<SyncResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<SyncResult> Sync(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? since, CancellationToken cancellationToken)
    {
        return materials.CatalogSyncSyncAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), since, cancellationToken);
    }

    // Signed addresses expire, so an answer carrying them is never stored nor revalidated.
    private async Task<ResolveResult> ResolveAsync(IEnumerable<string?> codes, string language, string purpose, CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        List<string> asked = [.. codes.OfType<string>().Distinct(StringComparer.Ordinal)];
        if (asked.Count == 0) return new ResolveResult();
        var resolved = await media.MediaResolveResolveAsync(new ResolveRequest { Codes = asked, Language = language, Purpose = purpose }, cancellationToken);
        MediaUrls.MakeAbsolute(resolved, address.Value.PublicBaseUrl ?? new Uri($"{Request.Scheme}://{Request.Host}"));
        return resolved;
    }

    // File() evaluates If-None-Match against the entity tag and answers 304 by itself.
    private FileContentResult JsonWithETag<T>(T detail)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(detail, json.Value.JsonSerializerOptions);
        Response.Headers.CacheControl = "private, no-cache";
        Response.Headers.Vary = "Accept-Language, Authorization";
        var etag = new EntityTagHeaderValue($"\"{Convert.ToHexStringLower(SHA256.HashData(body).AsSpan(0, 16))}\"");
        return File(body, "application/json; charset=utf-8", lastModified: null, entityTag: etag);
    }
}
