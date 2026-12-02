using System.Net.Mime;
using Materials.Api.Http;
using Materials.Application;
using Materials.Application.Features;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.DeleteLanguage;
using Materials.Application.Features.Languages.ListLanguages;
using Materials.Application.Features.Languages.UpsertLanguage;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Controllers.Editorial;

[ApiController]
[Route("v1/editorial/languages")]
[Authorize(Policy = MaterialsScopes.ContentRead)]
public sealed class EditorialLanguagesController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<ItemList<LanguageDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public async Task<IResult> List(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListLanguagesQuery(), cancellationToken);
        if (!result.TryGetValue(out var languages, out var failure)) return Problem(failure);
        return TypedResults.Ok(languages);
    }

    [HttpPut("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    public async Task<IResult> Upsert(string code, LanguageInput input, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new UpsertLanguageCommand(RequestCodes.Language(code), input), cancellationToken);
        if (!result.TryGetValue(out var upserted, out var failure)) return Problem(failure);
        return upserted.Created ? TypedResults.Created(Request.Path.Value, upserted.Value) : TypedResults.Ok(upserted.Value);
    }

    [HttpDelete("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IResult> Delete(string code, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeleteLanguageCommand(RequestCodes.Language(code)), cancellationToken);
        if (result.TryGetFailure(out var failure)) return Problem(failure);
        return TypedResults.NoContent();
    }
}
