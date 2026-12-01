using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Common;

/// <summary>
/// Nieaktualne tłumaczenie (D7): wersja ma wersję źródłową, a w linii języka źródła tego samego rodzica istnieje
/// wersja opublikowana lub później wycofana, oznaczona jako zmiana istotna, o numerze wyższym niż źródło.
/// Liczone przy odczycie, bez kolumny; ta sama reguła dla materiałów i kursów.
/// </summary>
public static class TranslationStaleness
{
    /// <param name="versionsOfParent">Wszystkie wersje rodzica (źródło tłumaczenia należy do tego samego rodzica).</param>
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionLineFact> versionsOfParent)
    {
        if (sourceVersionId is not { } sourceId || versionsOfParent.FirstOrDefault(v => v.Id == sourceId) is not { } source)
        {
            return false;
        }

        return versionsOfParent.Any(v =>
            v.Language == source.Language
            && v.VersionNo > source.VersionNo
            && v.IsMajorChange
            && v.State is VersionState.Published or VersionState.Withdrawn);
    }
}
