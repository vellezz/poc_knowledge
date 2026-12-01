using Materials.Catalog.Application.Common;
using Materials.Catalog.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Application.Versions;

/// <summary>
/// Istnienie kodów słownikowych wskazanych przez wersję: experience (bez języka) i tagi (w języku wersji).
/// Wspólne dla zapisu wersji materiału i wersji kursu. Kody porównywane bez rozróżniania wielkości liter, jak w bazie.
/// </summary>
internal static class DictionaryChecks
{
    public static async Task ExperiencesAndTagsAsync(
        CatalogDbContext db, string language, IReadOnlyList<string?>? experiences, IReadOnlyList<string?>? tags,
        List<ValidationError> errors, CancellationToken ct)
    {
        var experienceCodes = Codes(experiences);
        var existingExperiences = await Existing(db.Experiences.Where(e => experienceCodes.Contains(e.Code)).Select(e => e.Code), ct);
        ReportMissing(errors, language, experiences, existingExperiences, i => $"experiences[{i}]", CatalogErrors.UnknownExperience, "Experience");

        var tagCodes = Codes(tags);
        var existingTags = await Existing(db.Tags.Where(t => t.Language == language && tagCodes.Contains(t.Code)).Select(t => t.Code), ct);
        ReportMissing(errors, language, tags, existingTags, i => $"tags[{i}]", CatalogErrors.UnknownTag, "Tag");
    }

    public static void ReportMissing(
        List<ValidationError> errors, string language, IReadOnlyList<string?>? codes, HashSet<string> existing,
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

    public static async Task<HashSet<string>> Existing(IQueryable<string> query, CancellationToken ct)
        => new(await query.ToListAsync(ct), StringComparer.OrdinalIgnoreCase);
}
