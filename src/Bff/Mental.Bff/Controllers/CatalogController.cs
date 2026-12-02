using System.Net.Mime;
using Bff.Common.Http;
using Mental.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Mental.Bff.Controllers;

/// <summary>
/// Odczyty czytelnika: <c>/v1/materials/…</c> odwzorowuje <c>/v1/catalog/…</c> serwisu ze stałym experience
/// <c>mental</c> i językiem z <c>Accept-Language</c>. Szczegóły materiału i kursu mają ETag BFF-a.
/// </summary>
[ApiController]
[Route("v1/materials")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class CatalogController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Lista opublikowanych materiałów (stronicowanie kursorem).</summary>
    [HttpGet("contents")]
    [ProducesResponseType<PageOfContentSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> ListContents(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? type, [FromQuery] string? tag,
        [FromQuery] string? level, [FromQuery] string? ageBand, [FromQuery] string? sort, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogContentsListAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), type, tag, level, ageBand, sort, cursor, limit, cancellationToken));

    /// <summary>Szczegóły materiału z ETagiem BFF-a (304 na pasujące <c>If-None-Match</c>).</summary>
    [HttpGet("contents/{slug}")]
    [ProducesResponseType<ReadingContentDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> GetContent(
        string slug, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResultWithETag(await materials.CatalogContentsGetAsync(slug, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Wiele materiałów naraz, po identyfikatorach albo slugach; niewidoczne są pomijane.</summary>
    [HttpPost("contents/batch")]
    [ProducesResponseType<ICollection<ContentSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Batch(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromBody] ContentBatchRequest body,
        CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogContentsBatchAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), body, cancellationToken));

    /// <summary>Paczka offline: szczegóły materiału i wszystkie pliki do pobrania.</summary>
    [HttpGet("contents/{slug}/offline")]
    [ProducesResponseType<OfflinePackage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Offline(
        string slug, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogContentsOfflineAsync(slug, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Lista opublikowanych kursów (stronicowanie kursorem).</summary>
    [HttpGet("courses")]
    [ProducesResponseType<PageOfCourseSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> ListCourses(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? tag, [FromQuery] string? level,
        [FromQuery] string? ageBand, [FromQuery] string? sort, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogCoursesListAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), tag, level, ageBand, sort, cursor, limit, cancellationToken));

    /// <summary>Szczegóły kursu z ETagiem BFF-a (304 na pasujące <c>If-None-Match</c>).</summary>
    [HttpGet("courses/{slug}")]
    [ProducesResponseType<ReadingCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> GetCourse(
        string slug, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResultWithETag(await materials.CatalogCoursesGetAsync(slug, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Opublikowane materiały, które odwołują się do kodu.</summary>
    [HttpGet("references")]
    [ProducesResponseType<PageOfContentSummary>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> References(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? kind, [FromQuery] string? code,
        [FromQuery] string? role, [FromQuery] string? cursor, [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogReferencesFindAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), kind, code, role, cursor, limit, cancellationToken));

    /// <summary>Wyszukiwanie pełnotekstowe z filtrami (stronicowanie kursorem).</summary>
    [HttpGet("search")]
    [ProducesResponseType<SearchPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Search(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? q, [FromQuery] string? type,
        [FromQuery] string? tag, [FromQuery] string? level, [FromQuery] string? ageBand, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogSearchSearchAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), q, type, tag, level, ageBand, cursor, limit, cancellationToken));

    /// <summary>Podpowiedzi tytułów dla wpisywanego tekstu.</summary>
    [HttpGet("search/suggest")]
    [ProducesResponseType<ICollection<Suggestion>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Suggest(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? q, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogSearchSuggestAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), q, cancellationToken));

    /// <summary>Synchronizacja katalogu od podanej chwili.</summary>
    [HttpGet("sync")]
    [ProducesResponseType<SyncResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Sync(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? since, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.CatalogSyncSyncAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), since, cancellationToken));
}
