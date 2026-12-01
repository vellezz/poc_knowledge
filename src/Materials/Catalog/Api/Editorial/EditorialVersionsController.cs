using System.Net.Mime;
using Materials.Catalog.Application.Features.Dictionaries;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Catalog.Api.Editorial;

/// <summary>
/// Redakcja: wersje materiałów — odczyt, zapis szkicu (autor), obieg, dziennik obiegu i porównanie. Rolę dla przejścia
/// sprawdza obieg (tabela przejść), bo zależy od przejścia; odczyty są dla każdej roli panelu.
/// </summary>
[ApiController]
[Route("v1/editorial/versions")]
[Authorize(Policy = Scopes.ContentRead)]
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
    [Authorize(Policy = Scopes.ContentWrite)]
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
        => Send(new SaveVersion(id, IfMatch.RowVersion(HttpContext), command, User.UserId(), User.EditorialGrants()), saved => EditorialResults.SavedVersion(Response, saved));

    /// <summary>Przejście obiegu wersji (np. do recenzji, zatwierdzenie, publikacja, wycofanie). Wymagane uprawnienie zależy od przejścia: do recenzji — <c>materials.content.write</c>; zatwierdzenie i odrzucenie — <c>materials.content.review</c>; publikacja, cofnięcie do szkicu i wycofanie — <c>materials.content.publish</c> (brak → 403).</summary>
    /// <param name="id">Identyfikator wersji.</param>
    /// <param name="body">Stan docelowy i komentarz.</param>
    [HttpPost("{id:guid}/transitions")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status400BadRequest)]
    [ProducesProblem(StatusCodes.Status404NotFound)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    [ProducesProblem(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
    public Task<IResult> Transition(Guid id, TransitionRequest body)
        => Send(new TransitionVersion(id, body.To, body.Comment, User.UserId(), User.EditorialGrants()), TypedResults.Ok);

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
