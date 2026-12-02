using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Terms.GetTerm;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetTerm(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesTermDto>>;
