using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.DeletePerson;
using Materials.Application.Features.Persons.GetPerson;
using Materials.Application.Features.Persons.ListPersons;
using Materials.Application.Features.Persons.UpsertPerson;
using Materials.Application.Paging;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/persons")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialPersonsController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<Page<DictionariesPersonDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(string? language, string? cursor, int? limit, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListPersonsQuery(language, cursor, limit), cancellationToken);
        if (!result.TryGetValue(out var page, out var failure)) return Problem(failure);
        return TypedResults.Ok(page);
    }

    [HttpGet("{code}/{language}")]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> Get(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetPersonQuery(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (!result.TryGetValue(out var person, out var failure)) return Problem(failure);
        return TypedResults.Ok(person);
    }

    [HttpPut("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<DictionariesPersonDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upsert(string code, string language, PersonInput input, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpsertPersonCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language), input), cancellationToken);
        if (!result.TryGetValue(out var upserted, out var failure)) return Problem(failure);
        return upserted.Created ? TypedResults.Created(Request.Path.Value, upserted.Value) : TypedResults.Ok(upserted.Value);
    }

    [HttpDelete("{code}/{language}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, string language, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeletePersonCommand(RequestCodes.Dictionary(code), RequestCodes.Language(language)), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
