using Materials.Domain.BuildingBlocks;
using Materials.Domain.Persons;
using MediatR;

namespace Materials.Application.Features.Persons.DeletePerson;

internal sealed class DeletePersonHandler(IPersonRepository persons) : IRequestHandler<DeletePersonCommand, Result>
{
    public async Task<Result> Handle(DeletePersonCommand command, CancellationToken cancellationToken)
    {
        var person = command is { Code: { } code, Language: { } language } ? await persons.FindAsync(code, language, cancellationToken) : null;
        if (person is null) return PersonErrors.NotFound(command.Code, command.Language);
        if (await persons.IsUsedByLiveContentAsync(person, cancellationToken)) return PersonErrors.InUse(person.Code, person.Language);
        persons.Remove(person);
        return Result.Success();
    }
}
