using Materials.Application.Common;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using ReferenceKind = Materials.Domain.Common.ReferenceKind;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

internal sealed class ReferenceChecks(IReferenceDirectory directory)
{
    public async Task<IReadOnlyList<ValidationError>> FindUnknownAsync(
        LanguageCode language, SaveVersionInput cmd, MarkupResult markup, ContentRevision revision, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        await CheckBodyAsync(language, markup, revision, errors, ct);
        await CheckDictionariesAsync(language, cmd, errors, ct);
        if (markup.IsValid)
        {
            CheckRequiredQuizzes(markup, revision, cmd.RequiredQuizCodes ?? [], errors);
        }

        return errors;
    }

    private async Task CheckBodyAsync(
        LanguageCode language, MarkupResult markup, ContentRevision revision, List<ValidationError> errors, CancellationToken ct)
    {
        var existingContents = await directory.ExistingContentSlugsAsync(CodesOf(markup, ReferenceKind.Content), ct);
        var existingTerms = await directory.ExistingTermsAsync(language, CodesOf(markup, ReferenceKind.Term), ct);
        var sources = revision.Sources.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        errors.AddRange(markup.References
            .Where(r => (r.Kind == ReferenceKind.Content && !existingContents.Contains(r.Code!)) || (r.Kind == ReferenceKind.Term && !existingTerms.Contains(r.Code!)))
            .Select(r => r.Kind == ReferenceKind.Content
                ? new ValidationError(CatalogErrors.UnknownContent, $"Materiał '{r.Code}' nie istnieje.", r.Line)
                : new ValidationError(CatalogErrors.UnknownTerm, $"Pojęcie '{r.Code}' nie istnieje.", r.Line))
            .Concat(markup.Citations.Where(c => !sources.Contains(c.Code))
                .Select(c => new ValidationError(CatalogErrors.UnknownSource, $"Źródło '{c.Code}' nie istnieje w bibliografii wersji.", c.Line)))
            .OrderBy(e => e.Line));
    }

    private async Task CheckDictionariesAsync(LanguageCode language, SaveVersionInput cmd, List<ValidationError> errors, CancellationToken ct)
    {
        await DictionaryChecks.ExperiencesAndTagsAsync(directory, language, cmd.Experiences, cmd.Tags, errors, ct);

        var personCodes = (cmd.Persons ?? []).Select(p => p?.PersonCode).ToList();
        var existingPersons = await directory.ExistingPersonsAsync(language, [.. DictionaryChecks.WellFormedCodes(personCodes).Distinct()], ct);
        DictionaryChecks.ReportMissing(errors, language, personCodes, existingPersons, i => $"persons[{i}].personCode", CatalogErrors.UnknownPerson, "Osoba");
    }

    private static void CheckRequiredQuizzes(MarkupResult markup, ContentRevision revision, IReadOnlyList<string> requiredQuizCodes, List<ValidationError> errors)
    {
        var quizzes = markup.References.Where(r => r.Kind == ReferenceKind.Quiz).Select(r => r.ExternalId)
            .Concat(revision.FollowUps.Where(f => f.Kind == ReferenceKind.Quiz).Select(f => (Guid?)f.ExternalId))
            .ToHashSet();

        for (var i = 0; i < requiredQuizCodes.Count; i++)
        {
            if (ExternalId.TryParse(requiredQuizCodes[i], out var id) && !quizzes.Contains(id))
            {
                errors.Add(ValidationError.ForField($"requiredQuizCodes[{i}]", CatalogErrors.UnknownRequiredQuiz,
                    $"Quiz '{requiredQuizCodes[i]}' nie jest wskazany w treści ani w liście „co dalej” tej wersji."));
            }
        }
    }

    private static List<string> CodesOf(MarkupResult markup, ReferenceKind kind)
        => [.. markup.References.Where(r => r.Kind == kind).Select(r => r.Code!)];
}
