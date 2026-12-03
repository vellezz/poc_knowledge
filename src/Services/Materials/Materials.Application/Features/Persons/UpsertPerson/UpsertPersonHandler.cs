using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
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
        if (!DictionaryCode.Create(command.Code).TryGetValue(out var code, out var invalidCode)) return invalidCode;
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (!await directory.LanguageExistsAsync(language, cancellationToken)) return LanguageErrors.Unknown(language);
        var input = command.Input;
        var person = await persons.FindAsync(code, language, cancellationToken);
        if (person is not null)
        {
            if (person.Describe(input.Name, input.Title, input.Bio, input.PhotoMediaCode).TryGetFailure(out var invalid)) return invalid;
            return new Upserted<DictionariesPersonDto>(ToDto(person), Created: false);
        }

        if (!Person.Create(code, language, input.Name, input.Title, input.Bio, input.PhotoMediaCode).TryGetValue(out person, out var failure)) return failure;
        persons.Add(person);
        return new Upserted<DictionariesPersonDto>(ToDto(person), Created: true);
    }

    private static DictionariesPersonDto ToDto(Person p)
        => new(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
