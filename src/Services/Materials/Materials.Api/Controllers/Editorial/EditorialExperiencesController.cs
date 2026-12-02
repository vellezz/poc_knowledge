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
public sealed class EditorialExperiencesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<ItemList<ExperienceDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List()
    {
        return Send(new ListExperiences(), TypedResults.Ok);
    }

    [HttpPut("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<ExperienceDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Upsert(string code, ExperienceInput input)
    {
        return Send(new UpsertExperience(RequestCodes.Experience(code), input), result => EditorialResults.Upserted(Request, result));
    }

    [HttpDelete("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code)
    {
        return Send(new DeleteExperience(RequestCodes.Experience(code)), EditorialResults.NoContent);
    }
}
