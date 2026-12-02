using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Languages;
using Materials.Domain.Markup;
using Materials.Domain.Persons;

namespace Materials.Application.Features.Persons.UpsertPerson;

/// <summary>Osoba w języku ze słownika: nowa albo opisana na nowo (zdjęcie to kod medium base62).</summary>
internal sealed class UpsertPersonHandler(IPersonRepository persons, IReferenceDirectory directory)
    : ICommandHandler<UpsertPerson, Result<Upserted<PersonDto>>>
{
    public async Task<Result<Upserted<PersonDto>>> Handle(UpsertPerson command, CancellationToken cancellationToken)
    {
        if (command.Language is not { } language || !await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var code = command.Code!.Value;
        var input = command.Input;
        Guid? photo = ExternalId.TryParse(input.PhotoMediaCode, out var photoId) ? photoId : null;
        var person = await persons.FindAsync(code, language, cancellationToken);
        if (person is not null)
        {
            person.Describe(input.Name!, input.Title, input.Bio, photo);
            return new Upserted<PersonDto>(ToDto(person), Created: false);
        }

        person = Person.Create(code, language, input.Name!, input.Title, input.Bio, photo);
        persons.Add(person);
        return new Upserted<PersonDto>(ToDto(person), Created: true);
    }

    private static PersonDto ToDto(Person p)
        => new(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
