using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.Persons;

public sealed class Person : AggregateRoot<PersonId>
{
    public const int NameMaxLength = 200;
    public const int TitleMaxLength = 200;

    private Person()
    {
        Name = string.Empty;
    }

    private Person(PersonId id, DictionaryCode code, LanguageCode language)
        : base(id)
    {
        Code = code;
        Language = language;
        Name = string.Empty;
    }

    public DictionaryCode Code { get; private set; }

    public LanguageCode Language { get; private set; }

    public string Name { get; private set; }

    public string? Title { get; private set; }

    public string? Bio { get; private set; }

    public Guid? PhotoMediaId { get; private set; }

    public static Result<Person> Create(DictionaryCode code, LanguageCode language, string? name, string? title, string? bio, string? photoMediaCode)
    {
        var person = new Person(PersonId.New(), code, language);
        if (person.Describe(name, title, bio, photoMediaCode).TryGetFailure(out var failure)) return failure;
        return person;
    }

    public Result Describe(string? name, string? title, string? bio, string? photoMediaCode)
    {
        List<ValidationError> errors =
        [
            .. FieldRules.Required("name", name, NameMaxLength),
            .. FieldRules.MaxLength("title", title, TitleMaxLength),
            .. photoMediaCode is null ? [] : FieldRules.ExternalCode("photoMediaCode", photoMediaCode),
        ];
        if (errors.Count > 0 || name is null) return Failure.Validation(errors);
        Name = name;
        Title = title;
        Bio = bio;
        PhotoMediaId = ExternalId.TryParse(photoMediaCode, out var photo) ? photo : null;
        return Result.Success();
    }
}
