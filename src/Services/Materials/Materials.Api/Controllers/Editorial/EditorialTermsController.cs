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
public sealed class EditorialTermsController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<Page<DictionariesTermDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List(string? language, string? cursor, int? limit)
    {
        return Send(new ListTerms(language, cursor, limit), TypedResults.Ok);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> Get(string code, string language)
    {
        return Send(new GetTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language)), TypedResults.Ok);
    }

    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesTermDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Upsert(string code, string language, TermInput input)
    {
        return Send(new UpsertTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), result => EditorialResults.Upserted(Request, result));
    }

    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code, string language)
    {
        return Send(new DeleteTerm(RequestCodes.Dictionary(code), RequestCodes.Language(language)), EditorialResults.NoContent);
    }
}
