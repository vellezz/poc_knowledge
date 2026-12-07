using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Markup;

namespace Materials.Domain.Common;

public sealed class ReferenceCheck(IReferenceDirectory directory)
{
    public Task<IReadOnlyList<ValidationError>> FindUnknownAsync(
        LanguageCode language, ContentRevision revision, MarkupResult body, CancellationToken ct)
        => FindUnknownAsync(language, body, revision.Experiences, revision.Tags, [.. revision.Persons.Select(p => p.Code)], ct);

    public Task<IReadOnlyList<ValidationError>> FindUnknownAsync(ContentVersion version, MarkupResult body, CancellationToken ct)
        => FindUnknownAsync(
            version.Language, body,
            [.. version.Experiences.Select(e => e.Code)], [.. version.Tags.Select(t => t.Code)],
            [.. version.People.OrderBy(p => p.Order).Select(p => p.Code)], ct);

    public async Task<IReadOnlyList<ValidationError>> FindUnknownAsync(
        LanguageCode language, CourseRevision revision, MarkupResult body, CancellationToken ct)
    {
        var lessons = revision.Modules.SelectMany(m => m.Lessons).Distinct().ToList();
        var existing = await directory.ExistingContentsAsync(lessons, ct);
        return
        [
            .. await FindUnknownAsync(language, body, revision.Experiences, revision.Tags, [], ct),
            .. revision.Modules.SelectMany((module, i) => module.Lessons.Select((lesson, j) => (lesson, field: $"modules[{i}].lessons[{j}]")))
                .Where(x => !existing.Contains(x.lesson))
                .Select(x => ValidationError.ForField(x.field, CatalogErrorCodes.UnknownContent, $"Materiał {x.lesson} nie istnieje.")),
        ];
    }

    public Task<IReadOnlyList<ValidationError>> FindUnknownAsync(CourseVersion version, MarkupResult body, CancellationToken ct)
        => FindUnknownAsync(
            version.Language, body, [.. version.Experiences.Select(e => e.Code)], [.. version.Tags.Select(t => t.Code)], [], ct);

    private async Task<IReadOnlyList<ValidationError>> FindUnknownAsync(
        LanguageCode language, MarkupResult body, IReadOnlyList<ExperienceCode> experiences, IReadOnlyList<DictionaryCode> tags,
        IReadOnlyList<DictionaryCode> persons, CancellationToken ct)
    {
        var contents = await directory.ExistingContentsAsync(ContentsOf(body), ct);
        var terms = await directory.ExistingTermsAsync(language, CodesOf(body, ReferenceKind.Term), ct);
        var existingPersons = await directory.ExistingPersonsAsync(language, [.. persons.Distinct()], ct);
        return
        [
            .. body.References.Select(reference => reference switch
            {
                { Kind: ReferenceKind.Content, ExternalId: { } id } when !contents.Contains(ContentId.From(id))
                    => new ValidationError(CatalogErrorCodes.UnknownContent, $"Materiał '{id}' nie istnieje.", reference.Line),
                { Kind: ReferenceKind.Term, Code: { } code } when !terms.Contains(code)
                    => new ValidationError(CatalogErrorCodes.UnknownTerm, $"Pojęcie '{code}' nie istnieje.", reference.Line),
                _ => null,
            }).OfType<ValidationError>(),
            .. await UnknownExperiencesAndTagsAsync(language, experiences, tags, ct),
            .. Unknown(persons, existingPersons, i => $"persons[{i}].personCode", CatalogErrorCodes.UnknownPerson, "Osoba", language),
        ];
    }

    private async Task<IReadOnlyList<ValidationError>> UnknownExperiencesAndTagsAsync(
        LanguageCode language, IReadOnlyList<ExperienceCode> experiences, IReadOnlyList<DictionaryCode> tags, CancellationToken ct)
    {
        var existingExperiences = await directory.ExistingExperiencesAsync([.. experiences.Distinct()], ct);
        var existingTags = await directory.ExistingTagsAsync(language, [.. tags.Distinct()], ct);
        return
        [
            .. Unknown(experiences, existingExperiences, i => $"experiences[{i}]", CatalogErrorCodes.UnknownExperience, "Experience", language),
            .. Unknown(tags, existingTags, i => $"tags[{i}]", CatalogErrorCodes.UnknownTag, "Tag", language),
        ];
    }

    private static IEnumerable<ValidationError> Unknown<TCode>(
        IReadOnlyList<TCode> codes, IReadOnlySet<TCode> existing, Func<int, string> field, string error, string what, LanguageCode language)
        => codes.Select((code, index) => (code, index))
            .Where(item => !existing.Contains(item.code))
            .Select(item => ValidationError.ForField(field(item.index), error, $"{what} '{item.code}' nie istnieje w języku '{language}'."));

    private static List<ContentId> ContentsOf(MarkupResult body)
        => [.. body.References.Where(r => r.Kind == ReferenceKind.Content).Select(r => r.ExternalId).OfType<Guid>().Select(ContentId.From)];

    private static List<string> CodesOf(MarkupResult body, ReferenceKind kind)
        => [.. body.References.Where(r => r.Kind == kind).Select(r => r.Code).OfType<string>()];
}
