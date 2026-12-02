using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Persons;

namespace Materials.Application.Features.Dictionaries;

internal sealed class DeletePersonHandler(IPersonRepository persons) : ICommandHandler<DeletePerson>
{
    public async Task<Result> Handle(DeletePerson command, CancellationToken cancellationToken)
    {
        var person = await persons.FindAsync(command.Code, command.Language, cancellationToken);
        if (person is null) return PersonErrors.NotFound(command.Code, command.Language);
        var deletion = person.Delete(await persons.IsUsedByLiveContentAsync(person, cancellationToken));
        if (deletion.IsSuccess) persons.Remove(person);
        return deletion;
    }
}
