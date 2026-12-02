using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Markup;
using Materials.Domain.Persons;
using MediatR;

namespace Materials.Application.Features.Persons.UpsertPerson;

internal sealed class UpsertPersonHandler(IPersonRepository persons, IReferenceDirectory directory)
    : IRequestHandler<UpsertPersonCommand, Result<Upserted<DictionariesPersonDto>>>
{
    public async Task<Result<Upserted<DictionariesPersonDto>>> Handle(UpsertPersonCommand command, CancellationToken cancellationToken)
    {
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var code = command.Code!.Value;
        var input = command.Input;
        Guid? photo = ExternalId.TryParse(input.PhotoMediaCode, out var photoId) ? photoId : null;
        var person = await persons.FindAsync(code, language, cancellationToken);
        if (person is not null)
        {
            person.Describe(input.Name!, input.Title, input.Bio, photo);
            return new Upserted<DictionariesPersonDto>(ToDto(person), Created: false);
        }

        person = Person.Create(code, language, input.Name!, input.Title, input.Bio, photo);
        persons.Add(person);
        return new Upserted<DictionariesPersonDto>(ToDto(person), Created: true);
    }

    private static DictionariesPersonDto ToDto(Person p)
        => new(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
