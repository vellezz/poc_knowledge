using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.UpsertLanguage;

[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertLanguage(LanguageCode? Code, LanguageInput Input) : ICommand<Result<Upserted<LanguageDto>>>, IRerunnableCommand;
