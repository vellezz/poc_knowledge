using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Tags.UpsertTag;

public sealed record UpsertTagCommand(DictionaryCode? Code, LanguageCode? Language, TagInput Input) : ICommand<Result<Upserted<DictionariesTagDto>>>;
