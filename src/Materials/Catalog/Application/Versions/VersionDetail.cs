using Materials.Catalog.Domain.Markup;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Application.Versions;

/// <summary>
/// Wersja dla panelu: wszystkie pola z markdownem, kolekcje, spisy odwołań i mediów, <c>rowVersion</c> (base64)
/// i <c>isStale</c> (D7). Enumy jako tekst, identyfikatory zewnętrzne jako base62 (D19).
/// </summary>
public sealed record VersionDetail(
    Guid Id, Guid ContentId, string Language, int VersionNo, string State,
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    string? ReviewComment, DateTimeOffset? PublishedAt, DateOnly? ReviewDueAt, bool IsMajorChange,
    Guid? SourceVersionId, bool IsStale,
    int? CompletionPercent, int? CompletionMinSec,
    string BodyMarkdown, string BodyJson, string BodyText, int BodyFormatVersion, int BodySchemaVersion,
    string? MinAppVersion, bool AllowOffline, long? OfflineSizeBytes,
    string RowVersion,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<VersionPersonDto> Persons, IReadOnlyList<SourceItem> Sources, IReadOnlyList<FollowUpDto> FollowUps,
    IReadOnlyList<ReferenceDto> References, IReadOnlyList<string> MediaCodes, IReadOnlyList<string> RequiredQuizCodes)
{
    internal static VersionDetail From(ContentVersion v, bool isStale) => new(
        v.Id, v.ContentId, v.Language, v.VersionNo, EnumText.ToText(v.State),
        v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand,
        v.ReviewComment, v.PublishedAt, v.ReviewDueAt, v.IsMajorChange,
        v.SourceVersionId, isStale,
        v.CompletionPercent, v.CompletionMinSec,
        v.BodyMarkdown, v.BodyJson, v.BodyText, v.BodyFormatVersion, v.BodySchemaVersion,
        v.MinAppVersion, v.AllowOffline, v.OfflineSizeBytes,
        Convert.ToBase64String(v.RowVersion),
        [.. v.Experiences.Select(e => e.ExperienceCode).Order(StringComparer.Ordinal)],
        [.. v.Tags.Select(t => t.TagCode).Order(StringComparer.Ordinal)],
        [.. v.People.OrderBy(p => p.Order).Select(p => new VersionPersonDto(p.PersonCode, EnumText.ToText(p.Role), p.Order))],
        [.. v.Sources.OrderBy(s => s.Order).Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
        [.. v.FollowUps.OrderBy(f => f.Order).Select(f => new FollowUpDto(
            EnumText.ToText(f.Kind), ExternalId.Format(f.ExternalId), f.Label, EnumText.ToText(f.Role), f.RequiredForCompletion, f.Order))],
        [.. v.References
            .OrderBy(r => r.Placement).ThenBy(r => r.Kind).ThenBy(r => r.Code).ThenBy(r => r.ExternalId)
            .Select(ReferenceDto.From)],
        [.. v.Media.Select(m => ExternalId.Format(m.MediaId)).Order(StringComparer.Ordinal)],
        [.. v.References.Where(r => r is { Kind: ReferenceKind.Quiz, RequiredForCompletion: true, ExternalId: not null })
            .Select(r => ExternalId.Format(r.ExternalId!.Value)).Distinct().Order(StringComparer.Ordinal)]);
}

public sealed record VersionPersonDto(string PersonCode, string Role, int Order);

public sealed record FollowUpDto(string Kind, string Code, string? Label, string Role, bool RequiredForCompletion, int Order);

/// <summary>Wiersz spisu odwołań; <see cref="Code"/> to base62 dla rodzajów zewnętrznych, kod własny dla <c>content|term</c>.</summary>
public sealed record ReferenceDto(string Kind, string Code, string Placement, string? Role, bool RequiredForCompletion)
{
    internal static ReferenceDto From(ContentVersionReference r) => new(
        EnumText.ToText(r.Kind),
        r.ExternalId is { } id ? ExternalId.Format(id) : r.Code ?? string.Empty,
        EnumText.ToText(r.Placement),
        r.Role is { } role ? EnumText.ToText(role) : null,
        r.RequiredForCompletion);
}
