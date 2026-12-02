using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.DeleteTag;
using Materials.Application.Features.Tags.GetTag;
using Materials.Application.Features.Tags.ListTags;
using Materials.Application.Features.Tags.UpsertTag;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/tags")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialTagsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<Page<DictionariesTagDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List(string? language, string? cursor, int? limit)
    {
        return Send(new ListTags(language, cursor, limit), TypedResults.Ok);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get(string code, string language)
    {
        return Send(new GetTag(RequestCodes.Dictionary(code), RequestCodes.Language(language)), TypedResults.Ok);
    }

    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Upsert(string code, string language, TagInput input)
    {
        return Send(new UpsertTag(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), result => EditorialResults.Upserted(Request, result));
    }

    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code, string language)
    {
        return Send(new DeleteTag(RequestCodes.Dictionary(code), RequestCodes.Language(language)), EditorialResults.NoContent);
    }
}
