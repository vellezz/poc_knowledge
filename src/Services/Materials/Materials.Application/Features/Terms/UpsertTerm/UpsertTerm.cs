using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Terms.UpsertTerm;

/// <summary>Utworzenie, zmiana albo przywrócenie pojęcia w języku (<c>PUT /v1/editorial/terms/{code}/{language}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertTerm(DictionaryCode? Code, LanguageCode? Language, TermInput Input) : ICommand<Result<Upserted<TermDto>>>, IRerunnableCommand;
