using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Application.Editorial;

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

        var existingTags = await directory.ExistingTagsAsync(language, [.. WellFormedCodes(tags).Distinct()], ct);
        ReportMissing(errors, language, tags, existingTags, i => $"tags[{i}]", CatalogErrors.UnknownTag, "Tag");
    }

    public static IReadOnlyList<ExperienceCode> WellFormedExperiences(IReadOnlyList<string?>? experiences)
        => [.. (experiences ?? []).Select(c => ExperienceCode.Create(c).TryGetValue(out var code, out _) ? code : (ExperienceCode?)null).OfType<ExperienceCode>()];

    public static void ReportMissing(
        List<ValidationError> errors, LanguageCode language, IReadOnlyList<string?>? codes, IReadOnlySet<DictionaryCode> existing,
        Func<int, string> field, string error, string what)
    {
        codes ??= [];
        for (var i = 0; i < codes.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(codes[i]) && !(DictionaryCode.Create(codes[i]).TryGetValue(out var code, out _) && existing.Contains(code)))
            {
                errors.Add(ValidationError.ForField(field(i), error, $"{what} '{codes[i]}' nie istnieje w języku '{language}'."));
            }
        }
    }

    public static IReadOnlyList<DictionaryCode> WellFormedCodes(IReadOnlyList<string?>? codes)
        => [.. (codes ?? []).Select(c => DictionaryCode.Create(c).TryGetValue(out var code, out _) ? code : (DictionaryCode?)null).OfType<DictionaryCode>()];
}
