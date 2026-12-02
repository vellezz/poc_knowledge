using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Application.Editorial;

/// <summary>
/// Istnienie kodów słownikowych wskazanych przez wersję: experience (bez języka) i tagi (w języku wersji).
/// Wspólne dla zapisu wersji materiału i wersji kursu. Tagi porównywane bez rozróżniania wielkości liter, jak w bazie;
/// experience w złym formacie nie może być w słowniku, więc też jest zgłaszane jako nieznane.
/// </summary>
internal static class DictionaryChecks
{
    public static async Task ExperiencesAndTagsAsync(
        IReferenceDirectory directory, LanguageCode language, IReadOnlyList<string?>? experiences, IReadOnlyList<string?>? tags,
        List<ValidationError> errors, CancellationToken ct)
    {
        var existingExperiences = await directory.ExistingExperiencesAsync([.. WellFormedExperiences(experiences).Distinct()], ct);
        experiences ??= [];
        for (var i = 0; i < experiences.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(experiences[i]) && !(ExperienceCode.Create(experiences[i]).TryGetValue(out var code, out _) && existingExperiences.Contains(code)))
            {
                errors.Add(ValidationError.ForField($"experiences[{i}]", CatalogErrors.UnknownExperience,
                    $"Experience '{experiences[i]}' nie istnieje w języku '{language}'."));
            }
        }

        var existingTags = await directory.ExistingTagsAsync(language, Codes(tags), ct);
        ReportMissing(errors, language, tags, existingTags, i => $"tags[{i}]", CatalogErrors.UnknownTag, "Tag");
    }

    /// <summary>
    /// Experience codes of the command list that are well formed. The rest are reported by <see cref="ExperiencesAndTagsAsync"/>
    /// (blank ones by field validation), so the domain refuses the save before their absence from the draft matters.
    /// </summary>
    public static IReadOnlyList<ExperienceCode> WellFormedExperiences(IReadOnlyList<string?>? experiences)
        => [.. (experiences ?? []).Select(c => ExperienceCode.Create(c).TryGetValue(out var code, out _) ? code : (ExperienceCode?)null).OfType<ExperienceCode>()];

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
