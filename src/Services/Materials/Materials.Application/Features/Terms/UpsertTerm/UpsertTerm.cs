using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Terms.UpsertTerm;

/// <summary>Utworzenie, zmiana albo przywrócenie pojęcia w języku (<c>PUT /v1/editorial/terms/{code}/{language}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertTerm(string Code, string Language, TermInput Input) : ICommand<Result<Upserted<TermDto>>>, IRerunnableCommand;
