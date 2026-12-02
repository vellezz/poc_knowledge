using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.DeleteTerm;
using Materials.Application.Features.Terms.GetTerm;
using Materials.Application.Features.Terms.ListTerms;
using Materials.Application.Features.Terms.UpsertTerm;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/terms")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialTermsController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<DictionariesTermDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? language, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListTermsQuery(language, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetTermQuery(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (!result.TryGetValue(out var term, out var failure)) return Problem(failure);
        return TypedResults.Ok(term);
    }

    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upsert(string code, string language, TermInput input, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpsertTermCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), cancellationToken);
        if (!result.TryGetValue(out var upserted, out var failure)) return Problem(failure);
        return upserted.Created ? TypedResults.Created(Request.Path.Value, upserted.Value) : TypedResults.Ok(upserted.Value);
    }

    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteTermCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
