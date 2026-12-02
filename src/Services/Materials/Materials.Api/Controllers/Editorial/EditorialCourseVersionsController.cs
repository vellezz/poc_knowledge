using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.CourseVersions.GetCourseVersion;
using Materials.Application.Features.CourseVersions.GetCourseWorkflowLog;
using Materials.Application.Features.CourseVersions.GetWrittenCourseVersion;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.CourseVersions.TransitionCourseVersion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>
/// Redakcja: wersje kursów — odczyt, zapis szkicu (autor), obieg i dziennik obiegu. Rolę dla przejścia sprawdza obieg
/// (tabela przejść wspólna z materiałami).
/// </summary>
[ApiController]
[Route("v1/editorial/course-versions")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialCourseVersionsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Limit ciała zapisu wersji kursu: do 50 modułów i 200 identyfikatorów lekcji to kilkanaście KB.</summary>
    public const long SaveBodyLimit = 256 * 1024;

    /// <summary>Wersja kursu; <c>ETag</c> = <c>rowVersion</c> do nagłówka <c>If-Match</c> przy zapisie.</summary>
    /// <param name="id">Identyfikator wersji kursu.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CourseVersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [RowVersionETag]
    public Task<IResult> Get(Guid id)
        => Send(new GetCourseVersion(id), version => EditorialResults.CourseVersion(Response, version));

    /// <summary>Zapis szkicu wersji kursu; wymaga <c>If-Match</c> z <c>rowVersion</c> (brak 428, konflikt 409).</summary>
    /// <param name="id">Identyfikator wersji kursu.</param>
    /// <param name="command">Pełna treść wersji kursu.</param>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [BodySizeLimit(SaveBodyLimit)]
    [RequiresIfMatch]
    [ProducesResponseType<SavedCourseVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    [ProducesProblem(StatusCodes.Status428PreconditionRequired)]
    [RowVersionETag]
    public Task<IResult> Save(Guid id, SaveCourseVersionCommand command)
        => SendThenRead(new SaveCourseVersion(id, IfMatch.RowVersion(HttpContext), command), new GetWrittenCourseVersion(id),
            saved => EditorialResults.SavedCourseVersion(Response, saved));

    /// <summary>Przejście obiegu wersji kursu. Wymagane uprawnienie zależy od przejścia: do recenzji — <c>materials.content.write</c>; zatwierdzenie i odrzucenie — <c>materials.content.review</c>; publikacja, cofnięcie do szkicu i wycofanie — <c>materials.content.publish</c> (brak → 403).</summary>
    /// <param name="id">Identyfikator wersji kursu.</param>
    /// <param name="body">Stan docelowy i komentarz.</param>
    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Transition(Guid id, TransitionRequest body)
        => SendThenRead(new TransitionCourseVersion(id, body.To, body.Comment), new GetWrittenCourseVersion(id), EditorialResults.Transitioned);

    /// <summary>Dziennik obiegu wersji kursu w kopercie <c>{ items }</c>.</summary>
    /// <param name="id">Identyfikator wersji kursu.</param>
    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> WorkflowLog(Guid id)
        => Send(new GetCourseWorkflowLog(id), EditorialResults.Items);
}
