using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Bff.Common.Http;
using Microsoft.AspNetCore.Mvc;

namespace Admin.Bff.Controllers;

/// <summary>
/// Wersje materiałów i ich obieg: <c>/v1/materials/editorial/versions</c> → <c>/v1/editorial/versions</c> serwisu.
/// <c>ETag</c> odczytu i zapisu oraz <c>If-Match</c> zapisu przechodzą bez zmian.
/// </summary>
[ApiController]
[Route("v1/materials/editorial/versions")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, MediaTypeNames.Application.ProblemJson)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout, MediaTypeNames.Application.ProblemJson)]
public sealed class VersionsController(IMaterialsApi materials) : ControllerBase
{
    /// <summary>Wersja materiału z treścią; <c>ETag</c> to jej <c>rowVersion</c>.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsGetAsync(id, cancellationToken));

    /// <summary>Zapisuje szkic wersji; <c>If-Match</c> z ostatniego <c>ETag</c>.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Save(
        Guid id, [FromBody] SaveVersionCommand body, [FromHeader(Name = "If-Match")] string ifMatch,
        CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsSaveAsync(id, body, ifMatch, cancellationToken));

    /// <summary>Wysyła wersję do recenzji.</summary>
    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Submit(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsSubmitAsync(id, body, cancellationToken));

    /// <summary>Zatwierdza wersję.</summary>
    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsApproveAsync(id, body, cancellationToken));

    /// <summary>Odrzuca wersję z uzasadnieniem.</summary>
    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectVersionRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsRejectAsync(id, body, cancellationToken));

    /// <summary>Cofa zatwierdzoną wersję do szkicu.</summary>
    [HttpPost("{id:guid}/send-back")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> SendBack(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsSendBackAsync(id, body, cancellationToken));

    /// <summary>Publikuje wersję.</summary>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Publish(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsPublishAsync(id, body, cancellationToken));

    /// <summary>Wycofuje opublikowaną wersję.</summary>
    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Withdraw(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsWithdrawAsync(id, body, cancellationToken));

    /// <summary>Dziennik obiegu wersji.</summary>
    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemListOfWorkflowLogItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> WorkflowLog(Guid id, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsWorkflowLogAsync(id, cancellationToken));

    /// <summary>Porównanie dwóch wersji.</summary>
    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Compare([FromQuery] Guid? left, [FromQuery] Guid? right, CancellationToken cancellationToken)
        => this.ToActionResult(await materials.EditorialVersionsCompareAsync(left, right, cancellationToken));
}
