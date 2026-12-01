using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Tags;

/// <summary>Tag: wpis słownika na kod i język z nazwą. Usunięcie twarde, zablokowane, gdy tag ma wersja nieusuniętego materiału.</summary>
public sealed class Tag : AggregateRoot<TagId>
{
    public const int NameMaxLength = 200;

    private Tag()
    {
        Name = string.Empty;
    }

    private Tag(TagId id, DictionaryCode code, LanguageCode language, string name)
        : base(id)
    {
        Code = code;
        Language = language;
        Name = name;
    }

    public DictionaryCode Code { get; private set; }

    public LanguageCode Language { get; private set; }

    public string Name { get; private set; }

    public static Tag Create(DictionaryCode code, LanguageCode language, string name)
        => new(TagId.New(), code, language, DictionaryText.Required(name, NameMaxLength));

    public void Rename(string name) => Name = DictionaryText.Required(name, NameMaxLength);

    /// <summary>Zgoda na usunięcie: nie, gdy tag ma wersja nieusuniętego materiału.</summary>
    public Result<Done> Delete(bool usedByLiveContent)
        => usedByLiveContent
            ? Failure.Conflict(CatalogErrorCodes.InUse, $"Tag '{Code}' ({Language}) jest przypisany do wersji materiału.")
            : Done.Value;
}
