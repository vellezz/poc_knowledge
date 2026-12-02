using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Tags.GetTag;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetTag(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesTagDto>>;
