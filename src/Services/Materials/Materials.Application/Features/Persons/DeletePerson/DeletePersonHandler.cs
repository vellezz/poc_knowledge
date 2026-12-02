using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Persons;

namespace Materials.Application.Features.Persons.DeletePerson;

/// <summary>Osoba przypisana do wersji żywego materiału zostaje; regułę sprawdza odczyt repozytorium.</summary>
internal sealed class DeletePersonHandler(IPersonRepository persons) : ICommandHandler<DeletePerson>
{
    public async Task<Result> Handle(DeletePerson command, CancellationToken cancellationToken)
    {
        var person = command is { Code: { } code, Language: { } language } ? await persons.FindAsync(code, language, cancellationToken) : null;
        if (person is null) return PersonErrors.NotFound(command.Code, command.Language);
        if (await persons.IsUsedByLiveContentAsync(person, cancellationToken)) return PersonErrors.InUse(person.Code, person.Language);
        persons.Remove(person);
        return Result.Success();
    }
}
