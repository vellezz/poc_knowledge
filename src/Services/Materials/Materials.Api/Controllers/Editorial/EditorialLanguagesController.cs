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
public sealed class EditorialLanguagesController(ISender sender) : ApiControllerBase(sender)
{
    [HttpGet]
    [ProducesResponseType<ItemList<LanguageDto>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    public Task<IResult> List()
    {
        return Send(new ListLanguages(), TypedResults.Ok);
    }

    [HttpPut("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
    [ProducesResponseType<LanguageDto>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Upsert(string code, LanguageInput input)
    {
        return Send(new UpsertLanguage(RequestCodes.Language(code), input), result => EditorialResults.Upserted(Request, result));
    }

    [HttpDelete("{code}")]
    [Authorize(Policy = MaterialsScopes.DictionariesWrite)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesProblem(StatusCodes.Status409Conflict)]
    public Task<IResult> Delete(string code)
    {
        return Send(new DeleteLanguage(RequestCodes.Language(code)), EditorialResults.NoContent);
    }
}
