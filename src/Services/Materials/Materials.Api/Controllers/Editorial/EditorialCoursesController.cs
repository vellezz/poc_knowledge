using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Courses;
using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.Courses.DeleteCourse;
using Materials.Application.Features.Courses.GetCourse;
using Materials.Application.Features.Courses.ListCourses;
using Materials.Application.Features.CourseVersions.CreateCourseVersion;
using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>Redakcja: kursy (D5 — tworzy i dodaje wersje autor, usuwa operator, czyta każda rola panelu).</summary>
[ApiController]
[Route("v1/editorial/courses")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialCoursesController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Tworzy kurs; 201 z adresem i identyfikatorem.</summary>
    /// <param name="body">Slug kursu.</param>
    [HttpPost]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<CreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Create(CreateCourseRequest body)
    {
        return Send(new CreateCourse(body.Slug), EditorialResults.CreatedCourse);
    }

    /// <summary>Lista kursów panelu z filtrami (stronicowanie kursorem).</summary>
    /// <param name="state">Stan wersji.</param>
    /// <param name="language">Kod języka wersji.</param>
    /// <param name="q">Fragment sluga albo tytułu.</param>
    /// <param name="cursor">Kursor następnej strony z poprzedniej odpowiedzi.</param>
    /// <param name="limit">Rozmiar strony.</param>
    [HttpGet]
    [ProducesResponseType<Page<CourseListItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List(string? state, string? language, string? q, string? cursor, int? limit)
    {
        return Send(new ListCourses(state, language, q, cursor, limit), TypedResults.Ok);
    }

    /// <summary>Kurs z wersjami we wszystkich językach.</summary>
    /// <param name="id">Identyfikator kursu.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CoursesCourseDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get(Guid id)
    {
        return Send(new GetCourse(id), TypedResults.Ok);
    }

    /// <summary>Miękkie usunięcie kursu (operator); 204.</summary>
    /// <param name="id">Identyfikator kursu.</param>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentDelete)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(Guid id)
    {
        return Send(new DeleteCourse(id), EditorialResults.NoContent);
    }

    /// <summary>Nowa wersja kursu w języku (pusta albo kopia wskazanej wersji); 201 z <c>ETag</c> = <c>rowVersion</c>.</summary>
    /// <param name="id">Identyfikator kursu.</param>
    /// <param name="body">Język i opcjonalna wersja źródłowa.</param>
    [HttpPost("{id:guid}/versions")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [ProducesResponseType<VersionCreatedResponse>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [RowVersionETag]
    public Task<IResult> AddVersion(Guid id, CreateCourseVersionRequest body)
    {
        return SendThenRead(new CreateCourseVersion(id, RequestCodes.Language(body.Language), body.FromVersionId), versionId => new GetWrittenCourseVersion(versionId),
            created => EditorialResults.CreatedCourseVersion(Response, created));
    }
}
