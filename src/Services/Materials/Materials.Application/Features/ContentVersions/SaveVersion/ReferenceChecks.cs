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

/// <summary>
/// Sprawdzenie istnienia kodów, na które wskazuje zapisywana (albo publikowana) wersja: materiały i pojęcia z treści,
/// źródła z bibliografii komendy, experience, tagi i osoby (tagi, osoby i pojęcia w języku wersji), quizy wymagane do
/// ukończenia. Kody porównywane bez rozróżniania wielkości liter, jak w bazie. Błędy niosą ścieżki pól komendy.
/// </summary>
internal sealed class ReferenceChecks(IReferenceDirectory directory)
{
    private const string ContentKind = "content";
    private const string TermKind = "term";
    private const string CiteKind = "cite";

    /// <summary>Kody wskazane przez zapis, których nie ma — pozycje listy błędów 422 (puste, gdy wszystkie istnieją).</summary>
    /// <param name="revision">Dane komendy po walidacji pól.</param>
    public async Task<IReadOnlyList<ValidationError>> FindUnknownAsync(
        LanguageCode language, SaveVersionCommand cmd, MarkupResult markup, ContentRevision revision, CancellationToken ct)
    {
        var errors = new List<ValidationError>();
        await CheckBodyAsync(language, cmd.BodyMarkdown ?? string.Empty, markup, revision, errors, ct);
        await CheckDictionariesAsync(language, cmd, errors, ct);
        if (markup.IsValid)
        {
            CheckRequiredQuizzes(markup, revision, cmd.RequiredQuizCodes ?? [], errors);
        }

        return errors;
    }

    private async Task CheckBodyAsync(
        LanguageCode language, string markdown, MarkupResult markup, ContentRevision revision, List<ValidationError> errors, CancellationToken ct)
    {
        var existingContents = await directory.ExistingContentSlugsAsync(CodesOf(markup, ContentKind), ct);
        var existingTerms = await directory.ExistingTermsAsync(language, CodesOf(markup, TermKind), ct);
        var sources = revision.Sources.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var reference in markup.References)
        {
            var (known, code, what) = reference.Kind switch
            {
                ContentKind => (existingContents.Contains(reference.Code), CatalogErrors.UnknownContent, "Materiał"),
                TermKind => (existingTerms.Contains(reference.Code), CatalogErrors.UnknownTerm, "Pojęcie"),
                CiteKind => (sources.Contains(reference.Code), CatalogErrors.UnknownSource, "Źródło"),
                _ => (true, string.Empty, string.Empty),
            };
            if (!known)
            {
                var line = ReferenceLineLocator.Find(markdown, reference.Kind, reference.Code);
                errors.Add(new ValidationError(code, $"{what} '{reference.Code}' nie istnieje{(reference.Kind == CiteKind ? " w bibliografii wersji" : "")}.", line));
            }
        }
    }

    /// <summary>Indeksy w błędach odnoszą się do list komendy (pozycje puste i powtórzone zgłasza walidacja pól).</summary>
    private async Task CheckDictionariesAsync(LanguageCode language, SaveVersionCommand cmd, List<ValidationError> errors, CancellationToken ct)
    {
        await DictionaryChecks.ExperiencesAndTagsAsync(directory, language, cmd.Experiences, cmd.Tags, errors, ct);

        var personCodes = (cmd.Persons ?? []).Select(p => p?.PersonCode).ToList();
        var existingPersons = await directory.ExistingPersonsAsync(language, DictionaryChecks.Codes(personCodes), ct);
        DictionaryChecks.ReportMissing(errors, language, personCodes, existingPersons, i => $"persons[{i}].personCode", CatalogErrors.UnknownPerson, "Osoba");
    }

    /// <summary>Każdy quiz wymagany z komendy musi być quizem, na który wersja wskazuje (w treści albo w „co dalej”).</summary>
    private static void CheckRequiredQuizzes(MarkupResult markup, ContentRevision revision, IReadOnlyList<string> requiredQuizCodes, List<ValidationError> errors)
    {
        var quizzes = markup.References.Where(r => r.Kind == "quiz")
            .Select(r => ExternalId.TryParse(r.Code, out var id) ? id : Guid.Empty)
            .Concat(revision.FollowUps.Where(f => f.Kind == ReferenceKind.Quiz).Select(f => f.ExternalId))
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

    private static List<string> CodesOf(MarkupResult markup, string kind)
        => [.. markup.References.Where(r => r.Kind == kind).Select(r => r.Code)];
}
