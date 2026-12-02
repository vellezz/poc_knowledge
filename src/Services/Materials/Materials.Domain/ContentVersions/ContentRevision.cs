using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;

namespace Materials.Domain.ContentVersions;

/// <summary>
/// Dane szkicu poza treścią, już zweryfikowane (zapis komendy albo kopia wersji): opis, próg ukończenia, ustawienia
/// offline i kolekcje w kolejności listy. <see cref="RequiredQuizIds"/> to quizy wymagane do ukończenia (z komendy i z „co dalej”).
/// </summary>
public sealed record ContentRevision(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    CompletionRule Completion,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<PersonCredit> Persons,
    IReadOnlyList<SourceEntry> Sources,
    IReadOnlyList<FollowUpEntry> FollowUps,
    IReadOnlySet<Guid> RequiredQuizIds)
{
    /// <summary>Pusty szkic: bez tytułu, treści i kolekcji.</summary>
    public static ContentRevision Empty { get; } = new(
        string.Empty, null, null, null, null, null, false, CompletionRule.None, null, false, null, [], [], [], [], [], new HashSet<Guid>());

    /// <summary>
    /// Dane istniejącej wersji (nowa wersja albo tłumaczenie). <c>IsMajorChange</c> nie przechodzi na kopię:
    /// opisuje zmianę wprowadzoną konkretną wersją, a nie treść.
    /// </summary>
    public static ContentRevision CopyOf(ContentVersion source) => new(
        source.Title, source.Summary, source.DurationSec, source.Level, source.AgeBand,
        source.ReviewDueAt, IsMajorChange: false,
        source.Completion,
        source.MinAppVersion, source.AllowOffline, source.OfflineSizeBytes,
        [.. source.Experiences.Select(e => e.Code)],
        [.. source.Tags.Select(t => t.Code)],
        [.. source.People.OrderBy(p => p.Order).Select(p => new PersonCredit(p.Code, p.Role))],
        [.. source.Sources.OrderBy(s => s.Order).Select(s => new SourceEntry(s.Code, s.Text, s.Url, s.Doi))],
        [.. source.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpEntry(f.Kind, f.ExternalId, f.Label, f.Role, f.RequiredForCompletion))],
        source.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
            .Select(r => r.ExternalId!.Value).ToHashSet());
}
