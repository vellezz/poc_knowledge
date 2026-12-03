using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Persons;
using MediatR;

namespace Materials.Application.Features.Persons.DeletePerson;

internal sealed class DeletePersonHandler(IPersonRepository persons) : IRequestHandler<DeletePersonCommand, Result>
{
    public async Task<Result> Handle(DeletePersonCommand command, CancellationToken cancellationToken)
    {
        if (!DictionaryCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        var person = await persons.FindAsync(code, language, cancellationToken);
        if (person is null) return PersonErrors.NotFound(code, language);
        if (await persons.IsUsedByLiveContentAsync(person, cancellationToken)) return PersonErrors.InUse(person.Code, person.Language);
        persons.Remove(person);
        return Result.Success();
    }
}
