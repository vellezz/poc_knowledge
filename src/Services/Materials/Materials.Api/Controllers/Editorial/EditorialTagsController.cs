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
public sealed class EditorialTagsController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<DictionariesTagDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? language, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListTagsQuery(language, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTagQuery(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (!result.TryGetValue(out var tag, out var failure)) return Problem(failure);
        return TypedResults.Ok(tag);
    }

    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTagDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upsert(string code, string language, TagInput input, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpsertTagCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), cancellationToken);
        if (!result.TryGetValue(out var upserted, out var failure)) return Problem(failure);
        return upserted.Created ? TypedResults.Created(Request.Path.Value, upserted.Value) : TypedResults.Ok(upserted.Value);
    }

    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteTagCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
