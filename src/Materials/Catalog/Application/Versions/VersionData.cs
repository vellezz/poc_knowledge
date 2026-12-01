using Materials.Catalog.Domain.Model;

namespace Materials.Catalog.Application.Versions;

/// <summary>Pozycja „co dalej” po walidacji: rodzaj i rola jako enumy, kod zdekodowany do GUID-a.</summary>
internal sealed record FollowUpData(ReferenceKind Kind, Guid ExternalId, string? Label, ReferenceRole Role, bool RequiredForCompletion);

/// <summary>
/// Dane wersji poza treścią, w postaci gotowej do zapisu — wspólne dla zapisu komendy i kopii wersji.
/// <see cref="RequiredQuizIds"/> to quizy wymagane do ukończenia (z komendy i z pozycji „co dalej”).
/// </summary>
internal sealed record VersionData(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    int? CompletionPercent, int? CompletionMinSec,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<(string Code, PersonRole Role)> Persons,
    IReadOnlyList<SourceItem> Sources,
    IReadOnlyList<FollowUpData> FollowUps,
    IReadOnlySet<Guid> RequiredQuizIds)
{
    /// <summary>Pusty szkic: bez tytułu, treści i kolekcji.</summary>
    public static VersionData Empty { get; } = new(
        string.Empty, null, null, null, null, null, false, null, null, null, false, null, [], [], [], [], [], new HashSet<Guid>());

    /// <summary>
    /// Kopia danych istniejącej wersji (nowa wersja albo tłumaczenie). <c>IsMajorChange</c> nie przechodzi na kopię:
    /// opisuje zmianę wprowadzoną konkretną wersją, a nie treść.
    /// </summary>
    public static VersionData CopyOf(ContentVersion source) => new(
        source.Title, source.Summary, source.DurationSec, source.Level, source.AgeBand,
        source.ReviewDueAt, IsMajorChange: false,
        source.CompletionPercent, source.CompletionMinSec,
        source.MinAppVersion, source.AllowOffline, source.OfflineSizeBytes,
        [.. source.Experiences.Select(e => e.ExperienceCode)],
        [.. source.Tags.Select(t => t.TagCode)],
        [.. source.People.OrderBy(p => p.Order).Select(p => (p.PersonCode, p.Role))],
        [.. source.Sources.OrderBy(s => s.Order).Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
        [.. source.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpData(f.Kind, f.ExternalId, f.Label, f.Role, f.RequiredForCompletion))],
        source.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
            .Select(r => r.ExternalId!.Value).ToHashSet());
}
