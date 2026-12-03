using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.ContentVersions;

public static class BrokenReferences
{
    public static async Task<IReadOnlyList<ValidationError>> FindAsync(
        ContentVersion version, MarkupResult body, IReferenceDirectory directory, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        var language = version.Language;

        var contents = CodesOf(version, ReferenceKind.Content);
        var terms = CodesOf(version, ReferenceKind.Term);
        var existingContents = await directory.ExistingContentSlugsAsync(contents, ct);
        var existingTerms = await directory.ExistingTermsAsync(language, terms, ct);
        errors.AddRange(MissingInBody(body, ReferenceKind.Content, contents, existingContents, CatalogErrorCodes.UnknownContent, "Materiał")
            .Concat(MissingInBody(body, ReferenceKind.Term, terms, existingTerms, CatalogErrorCodes.UnknownTerm, "Pojęcie"))
            .OrderBy(e => e.Line ?? int.MaxValue));

        var experiences = version.Experiences.Select(e => e.Code).ToList();
        var existingExperiences = await directory.ExistingExperiencesAsync([.. experiences.Distinct()], ct);
        errors.AddRange(experiences.Select((code, index) => (code, index))
            .Where(item => !existingExperiences.Contains(item.code))
            .Select(item => ValidationError.ForField($"experiences[{item.index}]", CatalogErrorCodes.UnknownExperience,
                $"Experience '{item.code}' nie istnieje w języku '{language}'.")));

        var tags = version.Tags.Select(t => t.Code).ToList();
        errors.AddRange(Missing(tags, await directory.ExistingTagsAsync(language, [.. tags.Distinct()], ct),
            language, i => $"tags[{i}]", CatalogErrorCodes.UnknownTag, "Tag"));

        var persons = version.People.Select(p => p.Code).ToList();
        errors.AddRange(Missing(persons, await directory.ExistingPersonsAsync(language, [.. persons.Distinct()], ct),
            language, i => $"persons[{i}].personCode", CatalogErrorCodes.UnknownPerson, "Osoba"));

        return errors;
    }

    private static List<string> CodesOf(ContentVersion version, ReferenceKind kind)
        => Distinct(version.References.Where(r => r.Kind == kind && r.Code is not null).Select(r => r.Code!));

    private static IEnumerable<ValidationError> MissingInBody(
        MarkupResult body, ReferenceKind kind, IEnumerable<string> codes, IReadOnlySet<string> existing, string error, string what)
        => codes.Where(code => !existing.Contains(code))
            .Select(code => new ValidationError(error, $"{what} '{code}' nie istnieje.", LineOf(body, kind, code)));

    private static int? LineOf(MarkupResult body, ReferenceKind kind, string code)
        => body.References.FirstOrDefault(r => r.Kind == kind && string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase))?.Line;

    private static IEnumerable<ValidationError> Missing(
        List<DictionaryCode> codes, IReadOnlySet<DictionaryCode> existing, LanguageCode language, Func<int, string> field, string error, string what)
        => codes.Select((code, index) => (code, index))
            .Where(item => !existing.Contains(item.code))
            .Select(item => ValidationError.ForField(field(item.index), error, $"{what} '{item.code}' nie istnieje w języku '{language}'."));

    private static List<string> Distinct(IEnumerable<string> codes) => [.. codes.Distinct(StringComparer.OrdinalIgnoreCase)];
}
