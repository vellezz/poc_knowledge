using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>
/// Istnienie kodów słownikowych wskazanych przez wersję: experience (bez języka) i tagi (w języku wersji).
/// Wspólne dla zapisu wersji materiału i wersji kursu. Kody porównywane bez rozróżniania wielkości liter, jak w bazie.
/// </summary>
internal static class DictionaryChecks
{
    public static async Task ExperiencesAndTagsAsync(
        IReferenceDirectory directory, LanguageCode language, IReadOnlyList<string?>? experiences, IReadOnlyList<string?>? tags,
        List<ValidationError> errors, CancellationToken ct)
    {
        var existingExperiences = await directory.ExistingExperiencesAsync(Codes(experiences), ct);
        ReportMissing(errors, language, experiences, existingExperiences, i => $"experiences[{i}]", CatalogErrors.UnknownExperience, "Experience");

        var existingTags = await directory.ExistingTagsAsync(language, Codes(tags), ct);
        ReportMissing(errors, language, tags, existingTags, i => $"tags[{i}]", CatalogErrors.UnknownTag, "Tag");
    }

    public static void ReportMissing(
        List<ValidationError> errors, LanguageCode language, IReadOnlyList<string?>? codes, IReadOnlySet<string> existing,
        Func<int, string> field, string error, string what)
    {
        codes ??= [];
        for (var i = 0; i < codes.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(codes[i]) && !existing.Contains(codes[i]!))
            {
                errors.Add(ValidationError.ForField(field(i), error, $"{what} '{codes[i]}' nie istnieje w języku '{language}'."));
            }
        }
    }

    public static List<string> Codes(IReadOnlyList<string?>? codes)
        => [.. (codes ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!).Distinct(StringComparer.OrdinalIgnoreCase)];
}
