using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Persons.UpsertPerson;

/// <summary>Utworzenie albo opis osoby w języku (<c>PUT /v1/editorial/persons/{code}/{language}</c>).</summary>
[RequiresScope(MaterialsScopes.DictionariesWrite)]
public sealed record UpsertPerson(string Code, string Language, PersonInput Input) : ICommand<Result<Upserted<PersonDto>>>, IRerunnableCommand;
