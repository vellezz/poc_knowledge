using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Persons.DeletePerson;

public sealed record DeletePersonCommand(string? Code, string? Language) : ICommand;
