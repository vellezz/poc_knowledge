using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Persons.UpsertPerson;

public sealed record UpsertPersonCommand(string? Code, string? Language, PersonInput Input) : ICommand<Result<Upserted<DictionariesPersonDto>>>;
