using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Tags.UpsertTag;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertTag(DictionaryCode? Code, LanguageCode? Language, TagInput Input) : ICommand<Result<Upserted<DictionariesTagDto>>>, IRerunnableCommand;
