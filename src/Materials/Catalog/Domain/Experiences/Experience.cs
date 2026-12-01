using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Experiences;

/// <summary>
/// Experience (D8): wpis słownika z nazwą; nowy wpis bez migracji. Usunięcie twarde, zablokowane, gdy kodu używa
/// jakakolwiek wersja materiału albo kursu.
/// </summary>
public sealed class Experience : AggregateRoot<ExperienceId>
{
    public const int NameMaxLength = 200;

    private Experience()
    {
        Name = string.Empty;
    }

    private Experience(ExperienceId id, DictionaryCode code, string name)
        : base(id)
    {
        Code = code;
        Name = name;
    }

    public DictionaryCode Code { get; private set; }

    public string Name { get; private set; }

    public static Experience Create(DictionaryCode code, string name)
        => new(ExperienceId.New(), code, DictionaryText.Required(name, NameMaxLength));

    public void Rename(string name) => Name = DictionaryText.Required(name, NameMaxLength);

    public Result<Done> Delete(bool usedByVersions)
        => usedByVersions
            ? Failure.Conflict(CatalogErrorCodes.InUse, $"Experience '{Code}' jest używane przez wersje materiałów lub kursów.")
            : Done.Value;
}
