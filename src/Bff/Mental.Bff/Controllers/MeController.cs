using System.Net.Mime;
using Bff.Common.Http;
using Mental.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Mental.Bff.Controllers;

/// <summary>
/// Dane użytkownika: <c>/v1/materials/me/…</c> odwzorowuje <c>/v1/me/…</c> serwisu. Użytkownika wyznacza serwis z
/// <c>sub</c> przekazanego tokenu — BFF nie przyjmuje ani nie przekazuje identyfikatora użytkownika.
/// </summary>
[ApiController]
[Route("v1/materials/me")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class MeController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Limit ciała partii zdarzeń — taki sam jak w serwisie (1 MiB).</summary>
    public const long EventsMaxBodyBytes = 1024 * 1024;

    /// <summary>Ulubione, od najnowszego dodania (stronicowanie kursorem).</summary>
    [HttpGet("favorites")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Favorites(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryFavoritesAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cursor, limit, cancellationToken));

    /// <summary>Historia, od najnowszej aktywności (stronicowanie kursorem).</summary>
    [HttpGet("history")]
    [ProducesResponseType<MyContentPage>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> History(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? status, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryHistoryAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), status, cursor, limit, cancellationToken));

    /// <summary>„Kontynuuj”: rozpoczęte, nieukończone materiały.</summary>
    [HttpGet("continue")]
    [ProducesResponseType<MyContentList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Continue(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] int? limit, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryContinueAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), limit, cancellationToken));

    /// <summary>Stan materiału użytkownika.</summary>
    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> ContentState(
        Guid contentId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryContentStateAsync(contentId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Kursy użytkownika z postępem.</summary>
    [HttpGet("courses")]
    [ProducesResponseType<MyCourseList>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Courses(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryCoursesAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Kurs użytkownika z postępem.</summary>
    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Course(
        Guid courseId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeLibraryCourseAsync(courseId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken));

    /// <summary>Partia zdarzeń użytkownika (język nie dotyczy); POST nie jest ponawiany.</summary>
    [HttpPost("events")]
    [RequestSizeLimit(EventsMaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Events([FromBody] EventsRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.MeEventsIngestAsync(MentalExperience.Code, body, cancellationToken));
}
