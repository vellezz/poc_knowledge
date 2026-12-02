using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Terms.GetTerm;

public sealed record GetTerm(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesTermDto>>;
