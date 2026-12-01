using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Persons;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

/// <summary>Osoba: wpis na kod i język; zdjęcie to identyfikator z rejestru mediów (base62 w API).</summary>
internal sealed class UpsertPersonHandler(
    IPersonRepository persons, IReferenceDirectory directory, ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IRequestHandler<UpsertPerson, Result<Upserted<PersonDto>>>
{
    public async Task<Result<Upserted<PersonDto>>> Handle(UpsertPerson request, CancellationToken ct)
    {
        var input = request.Input;
        var errors = new List<ValidationError>();
        var key = await DictionaryKeys.ValidateAsync(directory, request.Code, request.Language, errors, ct);
        FieldRules.RequiredText(errors, "name", input.Name, Person.NameMaxLength);
        FieldRules.MaxLength(errors, "title", input.Title, Person.TitleMaxLength);
        Guid? photo = null;
        if (input.PhotoMediaCode is not null && FieldRules.ExternalCode(errors, "photoMediaCode", input.PhotoMediaCode, out var photoId))
        {
            photo = photoId;
        }

        if (errors.Count > 0)
        {
            return Failure.Validation(errors);
        }

        var (code, language) = key!.Value;
        return await DictionaryUpsert.WithRetryAsync<Upserted<PersonDto>>(unitOfWork, persistence, async () =>
        {
            var person = await persons.FindAsync(code.Value, language.Value, ct);
            var created = person is null;
            if (person is null)
            {
                person = Person.Create(code, language, input.Name!, input.Title, input.Bio, photo);
                persons.Add(person);
            }
            else
            {
                person.Describe(input.Name!, input.Title, input.Bio, photo);
            }

            return () => new Upserted<PersonDto>(ToDto(person), created);
        }, ct);
    }

    private static PersonDto ToDto(Person p)
        => new(p.Code.Value, p.Language.Value, p.Name, p.Title, p.Bio, p.PhotoMediaId is { } id ? ExternalId.Format(id) : null);
}
