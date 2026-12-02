using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Editorial;
using Materials.Application.Features;
using Materials.Application.Features.ContentVersions.ApproveVersion;
using Materials.Application.Features.ContentVersions.CompareVersions;
using Materials.Application.Features.ContentVersions.GetVersion;
using Materials.Application.Features.ContentVersions.GetWorkflowLog;
using Materials.Application.Features.ContentVersions.GetWrittenVersion;
using Materials.Application.Features.ContentVersions.PublishVersion;
using Materials.Application.Features.ContentVersions.RejectVersion;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.ContentVersions.SendVersionBackToDraft;
using Materials.Application.Features.ContentVersions.SubmitVersionForReview;
using Materials.Application.Features.ContentVersions.WithdrawVersion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

/// <summary>
/// Redakcja: wersje materiałów — odczyt, zapis szkicu (autor), operacje obiegu, dziennik obiegu i porównanie. Każda operacja
/// obiegu ma własny adres; uprawnienie do niej sprawdza domena, odczyty są dla każdej roli panelu.
/// </summary>
[ApiController]
[Route("v1/editorial/versions")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialVersionsController(ISender sender) : ApiControllerBase(sender)
{
    /// <summary>Limit ciała zapisu wersji: treść ma najwyżej 1 000 000 znaków, reszta komendy jest mała.</summary>
    public const long SaveBodyLimit = 2 * 1024 * 1024;

    /// <summary>Wersja materiału; <c>ETag</c> = <c>rowVersion</c> do nagłówka <c>If-Match</c> przy zapisie.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [RowVersionETag]
    public Task<IResult> Get(Guid id)
        => Send(new GetVersion(id), version => EditorialResults.Version(Response, version));

    /// <summary>Zapis szkicu wersji; wymaga <c>If-Match</c> z <c>rowVersion</c> (brak 428, konflikt 409).</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="command">Pełna treść wersji.</param>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = MaterialsScopes.ContentWrite)]
    [BodySizeLimit(SaveBodyLimit)]
    [RequiresIfMatch]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status413PayloadTooLarge)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    [ProducesProblem(StatusCodes.Status428PreconditionRequired)]
    [RowVersionETag]
    public Task<IResult> Save(Guid id, SaveVersionCommand command)
        => SendThenRead(new SaveVersion(id, IfMatch.RowVersion(HttpContext), command), new GetWrittenVersion(id), saved => EditorialResults.SavedVersion(Response, saved));

    /// <summary>Autor oddaje szkic do recenzji (<c>draft → in_review</c>); wymaga <c>materials.content.write</c>. Uwaga z poprzedniej recenzji znika. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Submit(Guid id, WorkflowRequest body)
        => SendThenRead(new SubmitVersionForReview(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Recenzent zatwierdza wersję w recenzji (<c>in_review → approved</c>); wymaga <c>materials.content.review</c>. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Approve(Guid id, WorkflowRequest body)
        => SendThenRead(new ApproveVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Recenzent odrzuca wersję w recenzji (<c>in_review → draft</c>); wymaga <c>materials.content.review</c> i komentarza, który zostaje przy wersji jako uwaga recenzji. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Reject(Guid id, RejectVersionRequest body)
        => SendThenRead(new RejectVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Redaktor cofa zatwierdzoną wersję do szkicu (<c>approved → draft</c>); wymaga <c>materials.content.publish</c>. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/send-back")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> SendBack(Guid id, WorkflowRequest body)
        => SendThenRead(new SendVersionBackToDraft(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Redaktor publikuje zatwierdzoną wersję (<c>approved → published</c>); wymaga <c>materials.content.publish</c>. Poprzednia opublikowana wersja w tym języku zostaje zastąpiona. Blokady publikacji to 409: <c>experience_required</c>, <c>completion_condition_required</c>, <c>invalid_body</c>, <c>broken_reference</c>. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Publish(Guid id, WorkflowRequest body)
        => SendThenRead(new PublishVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Redaktor wycofuje opublikowaną wersję (<c>published → withdrawn</c>); wymaga <c>materials.content.publish</c>. Stan końcowy. Zły stan wersji to 409 <c>invalid_transition</c>, brak uprawnienia — 403.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Komentarz operacji.</param>
    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Withdraw(Guid id, WorkflowRequest body)
        => SendThenRead(new WithdrawVersion(id, body.Comment), new GetWrittenVersion(id), EditorialResults.Transitioned);

    /// <summary>Dziennik obiegu wersji w kopercie <c>{ items }</c>.</summary>
    /// <param name="id">Identyfikator wersji.</param>
    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemList<WorkflowLogItem>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> WorkflowLog(Guid id)
        => Send(new GetWorkflowLog(id), EditorialResults.Items);

    /// <summary>Porównanie dwóch wersji materiału.</summary>
    /// <param name="left">Identyfikator pierwszej wersji.</param>
    /// <param name="right">Identyfikator drugiej wersji.</param>
    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    public Task<IResult> Compare(Guid? left, Guid? right)
        => Send(new CompareVersions(left, right), TypedResults.Ok);
}
