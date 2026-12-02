using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Experiences;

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

    private Experience(ExperienceId id, ExperienceCode code, string name)
        : base(id)
    {
        Code = code;
        Name = name;
    }

    public ExperienceCode Code { get; private set; }

    public string Name { get; private set; }

    public static Experience Create(ExperienceCode code, string name)
        => new(ExperienceId.New(), code, DictionaryText.Required(name, NameMaxLength));

    public void Rename(string name) => Name = DictionaryText.Required(name, NameMaxLength);
}
