using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Languages;

public sealed class Language : AggregateRoot<LanguageId>
{
    public const int NameMaxLength = 100;

    private Language()
    {
        Name = string.Empty;
    }

    private Language(LanguageId id, LanguageCode code)
        : base(id)
    {
        Code = code;
        Name = string.Empty;
    }

    public LanguageCode Code { get; private set; }

    public string Name { get; private set; }

    public Collation Collation { get; private set; }

    public static Language Create(LanguageCode code, string name, Collation collation)
    {
        var language = new Language(LanguageId.New(), code);
        language.Describe(name, collation);
        return language;
    }

    public void Describe(string name, Collation collation)
    {
        Name = DictionaryText.Required(name, NameMaxLength);
        Collation = collation;
    }
}
