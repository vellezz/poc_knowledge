using Bff.Experience.Shared.Clients.Materials;
using Bff.Experience.Shared.Composition;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Controllers;

/// <summary>
/// Odczyty czytelnika: <c>/v1/materials/…</c> odwzorowuje <c>/v1/catalog/…</c> serwisu (bez składania ekranów —
/// identyfikatory mediów, testów i ćwiczeń przechodzą tak, jak je podaje serwis). Szczegóły materiału i kursu mają
/// ETag BFF-a.
/// </summary>
[Route("v1/materials")]
public sealed class MaterialsCatalogController(IMaterialsApi materials, BffExperience experience)
    : MaterialsControllerBase(materials, experience)
{
    /// <summary>
    /// Limit ciała batcha: serwis nie ustawia własnego dla <c>POST /v1/catalog/contents/batch</c>, więc obowiązuje domyślny
    /// limit Kestrela (30 000 000 bajtów) — BFF przyjmuje tyle samo.
    /// </summary>
    public const long BatchMaxBodyBytes = 30_000_000;

    /// <summary>→ <c>GET /v1/catalog/contents</c>.</summary>
    [HttpGet("contents")]
    public async Task<IActionResult> ListContents(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.CatalogContentsListAsync(Experience, language, Query("type"), Query("tag"), Query("level"),
            Query("ageBand"), Query("sort"), Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/catalog/contents/{slug}</c>, z ETagiem BFF-a.</summary>
    [HttpGet("contents/{slug}")]
    public async Task<IActionResult> GetContent(string slug, CancellationToken cancellationToken)
        => ForwardWithETag(await Materials.CatalogContentsGetAsync(slug, Experience, Language, cancellationToken));

    /// <summary>→ <c>POST /v1/catalog/contents/batch</c>; ciało przechodzi bajt w bajt, strumieniowo.</summary>
    [HttpPost("contents/batch")]
    public async Task<IActionResult> Batch(CancellationToken cancellationToken)
    {
        var language = Language;
        if (OpenBody(BatchMaxBodyBytes, out var body) is { } problem)
        {
            return problem;
        }

        var request = new ContentBatchRequest(body, Request.ContentType, Request.ContentLength);
        return Forward(await Materials.CatalogContentsBatchAsync(Experience, language, request, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/catalog/contents/{slug}/offline</c>.</summary>
    [HttpGet("contents/{slug}/offline")]
    public async Task<IActionResult> Offline(string slug, CancellationToken cancellationToken)
        => Forward(await Materials.CatalogContentsOfflineAsync(slug, Experience, Language, cancellationToken));

    /// <summary>→ <c>GET /v1/catalog/courses</c>.</summary>
    [HttpGet("courses")]
    public async Task<IActionResult> ListCourses(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.CatalogCoursesListAsync(Experience, language, Query("tag"), Query("level"), Query("ageBand"),
            Query("sort"), Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/catalog/courses/{slug}</c>, z ETagiem BFF-a.</summary>
    [HttpGet("courses/{slug}")]
    public async Task<IActionResult> GetCourse(string slug, CancellationToken cancellationToken)
        => ForwardWithETag(await Materials.CatalogCoursesGetAsync(slug, Experience, Language, cancellationToken));

    /// <summary>→ <c>GET /v1/catalog/references</c>.</summary>
    [HttpGet("references")]
    public async Task<IActionResult> References(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.CatalogReferencesFindAsync(Experience, language, Query("kind"), Query("code"), Query("role"),
            Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/catalog/search</c>.</summary>
    [HttpGet("search")]
    public async Task<IActionResult> Search(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.CatalogSearchSearchAsync(Experience, language, Query("q"), Query("type"), Query("tag"),
            Query("level"), Query("ageBand"), Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/catalog/search/suggest</c>.</summary>
    [HttpGet("search/suggest")]
    public async Task<IActionResult> Suggest(CancellationToken cancellationToken)
        => Forward(await Materials.CatalogSearchSuggestAsync(Experience, Language, Query("q"), cancellationToken));

    /// <summary>→ <c>GET /v1/catalog/sync</c>.</summary>
    [HttpGet("sync")]
    public async Task<IActionResult> Sync(CancellationToken cancellationToken)
        => Forward(await Materials.CatalogSyncSyncAsync(Experience, Language, Query("since"), cancellationToken));
}
