using System.Net.Mime;
using Media.Api.Http;
using Media.Api.Requests;
using Media.Application;
using Media.Application.Features;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Media.Api.Controllers;

[Route("v1/media/resolve")]
[Authorize(Policy = MediaScopes.Access)]
public sealed class MediaResolveController(ISender sender) : ApiControllerBase
{
    /// <summary>Tymczasowe, podpisane adresy plików z tekstami w języku czytelnika.</summary>
    [HttpPost]
    [ProducesResponseType<ResolveResult>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Resolve(ResolveRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResolveMediaQuery(request.Codes, request.Language, request.Purpose, request.WithBin), cancellationToken);
        if (!result.TryGetValue(out var resolved, out var failure)) return Problem(failure);
        return TypedResults.Ok(resolved);
    }
}
