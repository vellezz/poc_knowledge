using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Terms.UpsertTerm;

public sealed record UpsertTermCommand(DictionaryCode? Code, LanguageCode? Language, TermInput Input) : ICommand<Result<Upserted<DictionariesTermDto>>>;
