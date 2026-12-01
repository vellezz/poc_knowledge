using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Languages;

/// <summary>
/// Język (D8): wpis słownika z nazwą i kolacją; nowy wpis bez migracji. Usunięcie twarde, zablokowane, gdy w języku jest
/// jakakolwiek wersja materiału albo kursu, tag, osoba albo nieusunięte pojęcie.
/// </summary>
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

    public Result<Done> Delete(bool inUse)
        => inUse
            ? Failure.Conflict(CatalogErrorCodes.InUse, $"Język '{Code}' jest używany przez wersje lub słowniki.")
            : Done.Value;
}
