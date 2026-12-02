using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Tags.GetTag;

public sealed record GetTag(DictionaryCode? Code, LanguageCode? Language) : IRequest<Result<DictionariesTagDto>>;
