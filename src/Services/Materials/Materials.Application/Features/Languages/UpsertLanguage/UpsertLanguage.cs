using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Languages.UpsertLanguage;

/// <summary>Utworzenie albo opis języka z kolacją SQL Server (<c>PUT /v1/editorial/languages/{code}</c>). <paramref name="Code"/> <c>null</c>: kod z adresu w złym formacie (422).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertLanguage(LanguageCode? Code, LanguageInput Input) : ICommand<Result<Upserted<LanguageDto>>>, IRerunnableCommand;
