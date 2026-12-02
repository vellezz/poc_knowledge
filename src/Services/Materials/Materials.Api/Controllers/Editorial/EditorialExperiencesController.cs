using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Experiences;
using Materials.Application.Features.Experiences.DeleteExperience;
using Materials.Application.Features.Experiences.ListExperiences;
using Materials.Application.Features.Experiences.UpsertExperience;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/experiences")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialExperiencesController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<ItemList<ExperienceDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListExperiencesQuery(), cancellationToken);
        if (!result.TryGetValue(out var experiences, out var failure)) return Problem(failure);
        return TypedResults.Ok(experiences);
    }

    [HttpPut("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upsert(string code, ExperienceInput input, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpsertExperienceCommand(RequestCodes.Experience(code), input), cancellationToken);
        if (!result.TryGetValue(out var upserted, out var failure)) return Problem(failure);
        return upserted.Created ? TypedResults.Created(Request.Path.Value, upserted.Value) : TypedResults.Ok(upserted.Value);
    }

    [HttpDelete("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteExperienceCommand(RequestCodes.Experience(code)), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
