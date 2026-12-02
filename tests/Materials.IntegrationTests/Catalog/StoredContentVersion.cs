using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.IntegrationTests.Catalog;

/// <summary>Wersja materiału odczytana wprost z bazy: kolumny wiersza wersji i wiersze jej kolekcji.</summary>
internal sealed class StoredContentVersion(
    ContentVersionRow version,
    List<ContentVersionExperienceRow> experiences,
    List<ContentVersionTagRow> tags,
    List<ContentVersionPersonRow> people,
    List<ContentVersionSourceRow> sources,
    List<ContentVersionFollowUpRow> followUps,
    List<ContentVersionReferenceRow> references,
    List<ContentVersionMediaRow> media)
{
    public Guid Id => version.Id;
    public Guid ContentId => version.ContentId;
    public string Language => version.Language.Value;
    public int VersionNo => version.VersionNo;
    public VersionState State => version.State;
    public string Title => version.Title;
    public string? Summary => version.Summary;
    public int? DurationSec => version.DurationSec;
    public string? Level => version.Level;
    public string? AgeBand => version.AgeBand;
    public string? ReviewComment => version.ReviewComment;
    public DateTimeOffset? PublishedAt => version.PublishedAt;
    public DateOnly? ReviewDueAt => version.ReviewDueAt;
    public bool IsMajorChange => version.IsMajorChange;
    public Guid? SourceVersionId => version.SourceVersionId;
    public int? CompletionPercent => version.CompletionPercent;
    public int? CompletionMinSec => version.CompletionMinSec;
    public string BodyMarkdown => version.BodyMarkdown;
    public string BodyJson => version.BodyJson;
    public string BodyText => version.BodyText;
    public int BodyFormatVersion => version.BodyFormatVersion;
    public int BodySchemaVersion => version.BodySchemaVersion;
    public string? MinAppVersion => version.MinAppVersion;
    public bool AllowOffline => version.AllowOffline;
    public long? OfflineSizeBytes => version.OfflineSizeBytes;
    public byte[] RowVersion => version.RowVersion;

    public List<ContentVersionExperienceRow> Experiences => experiences;
    public List<ContentVersionTagRow> Tags => tags;
    public List<ContentVersionPersonRow> People => people;
    public List<ContentVersionSourceRow> Sources => sources;
    public List<ContentVersionFollowUpRow> FollowUps => followUps;
    public List<ContentVersionReferenceRow> References => references;
    public List<ContentVersionMediaRow> Media => media;
}
