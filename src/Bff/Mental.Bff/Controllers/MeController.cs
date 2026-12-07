using System.Net.Mime;
using Mental.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;

namespace Mental.Bff.Controllers;

[ApiController]
[Route("v1/materials/me")]
public sealed class MeController(IMaterialsApi materials) : ControllerBase
{
    public const long EventsMaxBodyBytes = 1024 * 1024;

    [HttpGet("favorites")]
    [ProducesResponseType<PageOfMyFavoriteItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfMyFavoriteItem> Favorites(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? cursor, [FromQuery] int? limit,
        CancellationToken cancellationToken)
    {
        return materials.MeLibraryFavoritesAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cursor, limit, cancellationToken);
    }

    [HttpGet("history")]
    [ProducesResponseType<PageOfMyContentItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<PageOfMyContentItem> History(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] string? status, [FromQuery] string? cursor,
        [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.MeLibraryHistoryAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), status, cursor, limit, cancellationToken);
    }

    [HttpGet("continue")]
    [ProducesResponseType<ItemListOfMyContentItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfMyContentItem> Continue(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, [FromQuery] int? limit, CancellationToken cancellationToken)
    {
        return materials.MeLibraryContinueAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), limit, cancellationToken);
    }

    [HttpGet("contents/{contentId:guid}/state")]
    [ProducesResponseType<ContentStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<ContentStateDto> ContentState(
        Guid contentId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        return materials.MeLibraryContentStateAsync(contentId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
    }

    [HttpGet("courses")]
    [ProducesResponseType<ItemListOfMyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfMyCourseDto> Courses(
        [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        return materials.MeLibraryCoursesAsync(MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType<MyCourseDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<MyCourseDto> Course(
        Guid courseId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        return materials.MeLibraryCourseAsync(courseId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
    }

    [HttpGet("courses/{courseId:guid}/state")]
    [ProducesResponseType<CourseStateDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
    public Task<CourseStateDto> CourseState(
        Guid courseId, [FromHeader(Name = "Accept-Language")] string? acceptLanguage, CancellationToken cancellationToken)
    {
        return materials.MeLibraryCourseStateAsync(courseId, MentalExperience.Code,
            RequestLanguage.FromAcceptLanguage(acceptLanguage), cancellationToken);
    }

    [HttpPost("events")]
    [RequestSizeLimit(EventsMaxBodyBytes)]
    [ProducesResponseType<EventsResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    public Task<EventsResponse> Events([FromBody] EventsRequest body, CancellationToken cancellationToken)
    {
        return materials.MeEventsIngestAsync(MentalExperience.Code, body, cancellationToken);
    }
}
