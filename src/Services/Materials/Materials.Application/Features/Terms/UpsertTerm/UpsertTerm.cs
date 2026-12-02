using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Terms.UpsertTerm;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertTerm(DictionaryCode? Code, LanguageCode? Language, TermInput Input) : ICommand<Result<Upserted<DictionariesTermDto>>>, IRerunnableCommand;
