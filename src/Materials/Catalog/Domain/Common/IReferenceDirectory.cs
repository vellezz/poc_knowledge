namespace Materials.Catalog.Domain.Common;

/// <summary>
/// Istnienie rzeczy, na które wskazuje zapisywana albo publikowana wersja: słowniki (języki, experience, tagi, osoby,
/// pojęcia) i żywe materiały. Kody porównywane bez rozróżniania wielkości liter, jak w bazie; zbiory wyników też.
/// </summary>
public interface IReferenceDirectory
{
    /// <summary>Kod języka w zapisie ze słownika albo <c>null</c>, gdy słownik go nie zna.</summary>
    Task<LanguageCode?> FindLanguageAsync(string code, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingExperiencesAsync(IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    /// <summary>Pojęcia nieusunięte w języku.</summary>
    Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    /// <summary>Slugi nieusuniętych materiałów.</summary>
    Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct);

    /// <summary>Identyfikatory nieusuniętych materiałów.</summary>
    Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
