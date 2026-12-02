using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Reading;
using Materials.Application.Features.Reading.GetPublishedCourse;
using Materials.Application.Features.Reading.ListPublishedCourses;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Reader;

/// <summary>Opublikowane kursy dla czytelnika (przez BFF): lista i szczegóły z modułami i widocznymi lekcjami.</summary>
[ApiController]
[Route("v1/catalog/courses")]
[Authorize(Policy = MaterialsScopes.CatalogRead)]
public sealed class CatalogCoursesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista opublikowanych kursów widocznych dla experience i języka żądania (stronicowanie kursorem).</summary>
    /// <param name="tag">Kod tagu.</param>
    /// <param name="level">Poziom.</param>
    /// <param name="ageBand">Przedział wieku.</param>
    /// <param name="sort">Kolejność listy.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet]
    [ProducesResponseType<Page<CourseSummary>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    public Task<IResult> List([FromQuery] ReaderParameters reader, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
        => Send(new ListPublishedCourses(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), new CourseListQuery(tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);

    /// <summary>Szczegóły kursu: moduły i widoczne lekcje.</summary>
    /// <param name="slug">Slug kursu.</param>
    /// <param name="reader">Experience i język żądania (wymagane).</param>
    [HttpGet("{slug}")]
    [ProducesResponseType<CourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Get([FromQuery] ReaderParameters reader, string slug)
        => Send(new GetPublishedCourse(RequestCodes.Experience(reader.Experience), RequestCodes.Language(reader.Language), slug), ReaderResponses.Ok);
}
