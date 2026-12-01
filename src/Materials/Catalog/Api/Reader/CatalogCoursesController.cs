using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Reader;

/// <summary>Opublikowane kursy dla czytelnika (przez BFF): lista i szczegóły z modułami i widocznymi lekcjami (z ETagiem).</summary>
[ApiController]
[Route("v1/catalog/courses")]
[Authorize(Policy = Policies.Reader)]
[ReaderRequest]
public sealed class CatalogCoursesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Lista opublikowanych kursów widocznych dla experience i języka żądania (stronicowanie kursorem).</summary>
    /// <param name="tag">Kod tagu.</param>
    /// <param name="level">Poziom.</param>
    /// <param name="ageBand">Przedział wieku.</param>
    /// <param name="sort">Kolejność listy.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    public Task<IResult> List(string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit)
        => Send(new ListPublishedCourses(RequestContext.Of(HttpContext), new CourseListQuery(tag, level, ageBand, sort, cursor, limit)),
            ReaderResponses.Ok);

    /// <summary>Szczegóły kursu: moduły i widoczne lekcje; silny <c>ETag</c>, 304 na pasujące <c>If-None-Match</c>.</summary>
    /// <param name="slug">Slug kursu.</param>
    [HttpGet("{slug}")]
    public Task<IResult> Get(string slug)
        => Send(new GetPublishedCourse(RequestContext.Of(HttpContext), slug), detail => ReaderResponses.WithETag(HttpContext, detail));
}
