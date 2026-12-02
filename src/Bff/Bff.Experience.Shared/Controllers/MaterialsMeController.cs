using Bff.Experience.Shared.Clients.Materials;
using Bff.Experience.Shared.Composition;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Experience.Shared.Controllers;

/// <summary>
/// Dane użytkownika: <c>/v1/materials/me/…</c> odwzorowuje <c>/v1/me/…</c> serwisu. Użytkownika wyznacza serwis z
/// <c>sub</c> przekazanego tokenu — BFF nie przyjmuje ani nie przekazuje żadnego identyfikatora użytkownika.
/// </summary>
[Route("v1/materials/me")]
public sealed class MaterialsMeController(IMaterialsApi materials, BffExperience experience)
    : MaterialsControllerBase(materials, experience)
{
    /// <summary>Limit ciała partii zdarzeń — taki sam jak w serwisie (<c>MeEventsController.MaxBodyBytes</c>, 1 MiB).</summary>
    public const long EventsMaxBodyBytes = 1024 * 1024;

    /// <summary>→ <c>GET /v1/me/favorites</c>.</summary>
    [HttpGet("favorites")]
    public async Task<IActionResult> Favorites(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.MeLibraryFavoritesAsync(Experience, language, Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/me/history</c>.</summary>
    [HttpGet("history")]
    public async Task<IActionResult> History(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.MeLibraryHistoryAsync(Experience, language, Query("status"), Query("cursor"), limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/me/continue</c>.</summary>
    [HttpGet("continue")]
    public async Task<IActionResult> Continue(CancellationToken cancellationToken)
    {
        var language = Language;
        if (ReadInt("limit", language, out var limit) is { } problem)
        {
            return problem;
        }

        return Forward(await Materials.MeLibraryContinueAsync(Experience, language, limit, cancellationToken));
    }

    /// <summary>→ <c>GET /v1/me/contents/{contentId}/state</c>.</summary>
    [HttpGet("contents/{contentId:guid}/state")]
    public async Task<IActionResult> ContentState(Guid contentId, CancellationToken cancellationToken)
        => Forward(await Materials.MeLibraryContentStateAsync(contentId, Experience, Language, cancellationToken));

    /// <summary>→ <c>GET /v1/me/courses</c>.</summary>
    [HttpGet("courses")]
    public async Task<IActionResult> Courses(CancellationToken cancellationToken)
        => Forward(await Materials.MeLibraryCoursesAsync(Experience, Language, cancellationToken));

    /// <summary>→ <c>GET /v1/me/courses/{courseId}</c>.</summary>
    [HttpGet("courses/{courseId:guid}")]
    public async Task<IActionResult> Course(Guid courseId, CancellationToken cancellationToken)
        => Forward(await Materials.MeLibraryCourseAsync(courseId, Experience, Language, cancellationToken));

    /// <summary>→ <c>POST /v1/me/events</c> (tylko <c>experience</c>; język nie dotyczy); ciało przechodzi bajt w bajt, bez ponowień.</summary>
    [HttpPost("events")]
    public async Task<IActionResult> Events(CancellationToken cancellationToken)
    {
        if (OpenBody(EventsMaxBodyBytes, out var body) is { } problem)
        {
            return problem;
        }

        var request = new EventsRequest(body, Request.ContentType, Request.ContentLength);
        return Forward(await Materials.MeEventsIngestAsync(Experience, request, cancellationToken));
    }
}
