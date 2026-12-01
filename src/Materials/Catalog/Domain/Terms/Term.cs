using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Terms;

/// <summary>
/// Pojęcie słowniczka: wpis na kod i język z definicją, usuwany miękko. Pojęcia, na które wskazuje opublikowana wersja
/// w tym języku, nie da się usunąć. Zmiana usuniętego pojęcia przywraca ten sam wpis.
/// </summary>
public sealed class Term : AggregateRoot<TermId>
{
    public const int NameMaxLength = 300;

    private Term()
    {
        Name = string.Empty;
        Definition = string.Empty;
    }

    private Term(TermId id, DictionaryCode code, LanguageCode language)
        : base(id)
    {
        Code = code;
        Language = language;
        Name = string.Empty;
        Definition = string.Empty;
    }

    public DictionaryCode Code { get; private set; }

    public LanguageCode Language { get; private set; }

    public string Name { get; private set; }

    public string Definition { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public bool IsDeleted { get; private set; }

    public static Term Create(DictionaryCode code, LanguageCode language, string name, string definition, DateTimeOffset now)
    {
        var term = new Term(TermId.New(), code, language);
        term.Revise(name, definition, now);
        return term;
    }

    /// <summary>Nowa nazwa i definicja; pojęcie usunięte wraca.</summary>
    public void Revise(string name, string definition, DateTimeOffset now)
    {
        Name = DictionaryText.Required(name, NameMaxLength);
        Definition = DictionaryText.Required(definition);
        IsDeleted = false;
        UpdatedAt = now;
    }

    /// <summary>Miękkie usunięcie; odmowa, gdy pojęcie wskazuje opublikowana wersja nieusuniętego materiału w tym języku.</summary>
    public Result<Done> Delete(bool usedByPublishedVersion, DateTimeOffset now)
    {
        if (usedByPublishedVersion)
        {
            return Failure.Conflict(CatalogErrorCodes.InUse, $"Pojęcie '{Code}' ({Language}) jest używane w opublikowanej wersji materiału.");
        }

        IsDeleted = true;
        UpdatedAt = now;
        return Done.Value;
    }
}
