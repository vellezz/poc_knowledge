using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Languages.UpsertLanguage;

/// <summary>Utworzenie albo opis języka z kolacją SQL Server (<c>PUT /v1/editorial/languages/{code}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertLanguage(string Code, LanguageInput Input) : ICommand<Result<Upserted<LanguageDto>>>, IRerunnableCommand;
