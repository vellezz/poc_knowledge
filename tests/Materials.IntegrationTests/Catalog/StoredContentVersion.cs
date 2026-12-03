using Materials.Application.Editorial;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;

namespace Materials.IntegrationTests.Catalog;

internal sealed class StoredContentVersion(ContentVersion version)
{
    public Guid Id => version.Id.Value;
    public Guid ContentId => version.ContentId.Value;
    public string Language => version.Language.Value;
    public int VersionNo => version.VersionNo.Value;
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
    public Guid? SourceVersionId => version.SourceVersionId?.Value;
    public int? CompletionPercent => version.Completion.Percent;
    public int? CompletionMinSec => version.Completion.MinSec;
    public string BodyMarkdown => version.Body.Markdown;
    public string BodyJson => version.Body.Json;
    public string BodyText => version.Body.Text;
    public int BodyFormatVersion => version.Body.FormatVersion;
    public int BodySchemaVersion => version.Body.SchemaVersion;
    public string? MinAppVersion => version.MinAppVersion;
    public bool AllowOffline => version.AllowOffline;
    public long? OfflineSizeBytes => version.OfflineSizeBytes;
    public string RowVersion => RowVersionText.Format(version.RowVersion);

    public IReadOnlyCollection<VersionExperience> Experiences => version.Experiences;
    public IReadOnlyCollection<VersionTag> Tags => version.Tags;
    public IReadOnlyCollection<VersionPerson> People => version.People;
    public IReadOnlyCollection<VersionSource> Sources => version.Sources;
    public IReadOnlyCollection<VersionFollowUp> FollowUps => version.FollowUps;
    public IReadOnlyCollection<VersionReference> References => version.References;
    public IReadOnlyCollection<VersionMedia> Media => version.Media;
}
