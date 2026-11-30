using Materials.Catalog.Common;
using Materials.Catalog.Entities;
using Materials.Markup;
using Materials.Shared.Results;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Versions;

/// <summary>
/// Sprawdzenie istnienia kodów, na które wskazuje zapisywana wersja: materiały i pojęcia z treści, źródła
/// z bibliografii komendy, experience, tagi i osoby (tagi, osoby i pojęcia w języku wersji),
/// quizy wymagane do ukończenia. Kody porównywane bez rozróżniania wielkości liter, jak w bazie.
/// </summary>
internal sealed class ReferenceChecks(CatalogDbContext db)
{
    private const string ContentKind = "content";
    private const string TermKind = "term";
    private const string CiteKind = "cite";

    /// <param name="data">Dane komendy po walidacji pól (źródła i pozycje „co dalej” bez błędów).</param>
    public async Task CheckAsync(
        string language, SaveVersionCommand cmd, MarkupResult markup, VersionData data, List<ValidationError> errors, CancellationToken ct)
    {
        await CheckBodyAsync(language, cmd.BodyMarkdown ?? string.Empty, markup, data, errors, ct);
        await CheckDictionariesAsync(language, cmd, errors, ct);
        if (markup.IsValid)
        {
            CheckRequiredQuizzes(markup, data, cmd.RequiredQuizCodes ?? [], errors);
        }
    }

    private async Task CheckBodyAsync(
        string language, string markdown, MarkupResult markup, VersionData data, List<ValidationError> errors, CancellationToken ct)
    {
        var contentCodes = CodesOf(markup, ContentKind);
        var existingContents = await Existing(db.Contents.Where(c => contentCodes.Contains(c.Slug)).Select(c => c.Slug), ct);

        var termCodes = CodesOf(markup, TermKind);
        var existingTerms = await Existing(
            db.Terms.Where(t => t.Language == language && termCodes.Contains(t.Code)).Select(t => t.Code), ct);

        var sources = data.Sources.Select(s => s.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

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
    private async Task CheckDictionariesAsync(string language, SaveVersionCommand cmd, List<ValidationError> errors, CancellationToken ct)
    {
        var experiences = Codes(cmd.Experiences);
        var existingExperiences = await Existing(db.Experiences.Where(e => experiences.Contains(e.Code)).Select(e => e.Code), ct);
        ReportMissing(cmd.Experiences, existingExperiences, i => $"experiences[{i}]", CatalogErrors.UnknownExperience, "Experience");

        var tags = Codes(cmd.Tags);
        var existingTags = await Existing(db.Tags.Where(t => t.Language == language && tags.Contains(t.Code)).Select(t => t.Code), ct);
        ReportMissing(cmd.Tags, existingTags, i => $"tags[{i}]", CatalogErrors.UnknownTag, "Tag");

        var personCodes = (cmd.Persons ?? []).Select(p => p?.PersonCode).ToList();
        var persons = Codes(personCodes);
        var existingPersons = await Existing(db.People.Where(p => p.Language == language && persons.Contains(p.Code)).Select(p => p.Code), ct);
        ReportMissing(personCodes, existingPersons, i => $"persons[{i}].personCode", CatalogErrors.UnknownPerson, "Osoba");

        void ReportMissing(IReadOnlyList<string?>? codes, HashSet<string> existing, Func<int, string> field, string error, string what)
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
    }

    private static List<string> Codes(IReadOnlyList<string?>? codes)
        => [.. (codes ?? []).Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c!).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Każdy quiz wymagany z komendy musi być quizem, na który wersja wskazuje (w treści albo w „co dalej”).</summary>
    private static void CheckRequiredQuizzes(MarkupResult markup, VersionData data, IReadOnlyList<string> requiredQuizCodes, List<ValidationError> errors)
    {
        var quizzes = markup.References.Where(r => r.Kind == "quiz")
            .Select(r => ExternalId.TryParse(r.Code, out var id) ? id : Guid.Empty)
            .Concat(data.FollowUps.Where(f => f.Kind == ReferenceKind.Quiz).Select(f => f.ExternalId))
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

    private static async Task<HashSet<string>> Existing(IQueryable<string> query, CancellationToken ct)
        => new(await query.ToListAsync(ct), StringComparer.OrdinalIgnoreCase);
}
