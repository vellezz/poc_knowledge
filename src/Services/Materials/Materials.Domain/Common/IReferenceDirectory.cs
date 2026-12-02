using Materials.Domain.Codes;

namespace Materials.Domain.Common;

/// <summary>
/// Istnienie rzeczy, na które wskazuje zapisywana albo publikowana wersja: słowniki (języki, experience, tagi, osoby,
/// pojęcia) i żywe materiały. Kody tagów, osób, pojęć i slugi porównywane bez rozróżniania wielkości liter, jak w bazie;
/// zbiory wyników też.
/// </summary>
public interface IReferenceDirectory
{
    /// <summary>Whether the language dictionary has the code.</summary>
    Task<bool> LanguageExistsAsync(LanguageCode code, CancellationToken ct);

    Task<IReadOnlySet<ExperienceCode>> ExistingExperiencesAsync(IReadOnlyCollection<ExperienceCode> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    /// <summary>Pojęcia nieusunięte w języku.</summary>
    Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct);

    /// <summary>Slugi nieusuniętych materiałów.</summary>
    Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct);

    /// <summary>Identyfikatory nieusuniętych materiałów.</summary>
    Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct);
}
