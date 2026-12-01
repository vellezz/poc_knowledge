using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Persons;

/// <summary>
/// Osoba z podpisu autora i recenzenta: wpis na kod i język. Zdjęcie to identyfikator z rejestru mediów. Usunięcie twarde,
/// zablokowane, gdy osobę ma wersja nieusuniętego materiału.
/// </summary>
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

    public static Person Create(DictionaryCode code, LanguageCode language, string name, string? title, string? bio, Guid? photoMediaId)
    {
        var person = new Person(PersonId.New(), code, language);
        person.Describe(name, title, bio, photoMediaId);
        return person;
    }

    /// <summary>Zastępuje wszystkie dane osoby (wpis „utwórz albo nadpisz”).</summary>
    public void Describe(string name, string? title, string? bio, Guid? photoMediaId)
    {
        Name = DictionaryText.Required(name, NameMaxLength);
        Title = DictionaryText.Optional(title, TitleMaxLength);
        Bio = bio;
        PhotoMediaId = photoMediaId;
    }

    /// <summary>Zgoda na usunięcie: nie, gdy osobę ma wersja nieusuniętego materiału.</summary>
    public Result<Done> Delete(bool usedByLiveContent)
        => usedByLiveContent
            ? Failure.Conflict(CatalogErrorCodes.InUse, $"Osoba '{Code}' ({Language}) jest przypisana do wersji materiału.")
            : Done.Value;
}
