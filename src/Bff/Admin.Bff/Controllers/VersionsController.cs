using System.Net.Mime;
using Admin.Bff.Clients.Materials;
using Microsoft.AspNetCore.Mvc;
using Refit;
using ProblemDetails = Microsoft.AspNetCore.Mvc.ProblemDetails;

namespace Admin.Bff.Controllers;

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
    [HttpGet("{id:guid}")]
    [ProducesResponseType<VersionDetail>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var response = await materials.EditorialVersionsGetAsync(id, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<SavedVersionResponse>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status428PreconditionRequired, MediaTypeNames.Application.ProblemJson)]
    public async Task<IActionResult> Save(
        Guid id, [FromBody] SaveVersionCommand body, [FromHeader(Name = "If-Match")] string ifMatch,
        CancellationToken cancellationToken)
    {
        var response = await materials.EditorialVersionsSaveAsync(id, body, ifMatch, cancellationToken);
        await response.EnsureSuccessStatusCodeAsync();
        Response.Headers.ETag = response.Headers?.ETag?.ToString();
        return Ok(response.Content);
    }

    [HttpPost("{id:guid}/submit")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Submit(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsSubmitAsync(id, body, cancellationToken);
    }

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Approve(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsApproveAsync(id, body, cancellationToken);
    }

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Reject(Guid id, [FromBody] RejectVersionRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsRejectAsync(id, body, cancellationToken);
    }

    [HttpPost("{id:guid}/send-back")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> SendBack(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsSendBackAsync(id, body, cancellationToken);
    }

    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Publish(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsPublishAsync(id, body, cancellationToken);
    }

    [HttpPost("{id:guid}/withdraw")]
    [ProducesResponseType<TransitionResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, MediaTypeNames.Application.ProblemJson)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, MediaTypeNames.Application.ProblemJson)]
    public Task<TransitionResult> Withdraw(Guid id, [FromBody] WorkflowRequest body, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsWithdrawAsync(id, body, cancellationToken);
    }

    [HttpGet("{id:guid}/workflow-log")]
    [ProducesResponseType<ItemListOfWorkflowLogItem>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<ItemListOfWorkflowLogItem> WorkflowLog(Guid id, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsWorkflowLogAsync(id, cancellationToken);
    }

    [HttpGet("compare")]
    [ProducesResponseType<VersionComparison>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<VersionComparison> Compare([FromQuery] Guid? left, [FromQuery] Guid? right, CancellationToken cancellationToken)
    {
        return materials.EditorialVersionsCompareAsync(left, right, cancellationToken);
    }
}
