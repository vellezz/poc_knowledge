using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionRow : IWorkflowVersion
{
    public Guid Id { get; set; }
    public Guid ContentId { get; set; }
    public string Language { get; set; } = string.Empty;
    public int VersionNo { get; set; }
    public VersionState State { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public int? DurationSec { get; set; }
    public string? Level { get; set; }
    public string? AgeBand { get; set; }
    public string? ReviewComment { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateOnly? ReviewDueAt { get; set; }
    public bool IsMajorChange { get; set; }
    public Guid? SourceVersionId { get; set; }
    public int? CompletionPercent { get; set; }
    public int? CompletionMinSec { get; set; }
    public string BodyMarkdown { get; set; } = string.Empty;
    public string BodyJson { get; set; } = string.Empty;
    public string BodyText { get; set; } = string.Empty;
    public int BodyFormatVersion { get; set; }
    public int BodySchemaVersion { get; set; }
    public string? MinAppVersion { get; set; }
    public bool AllowOffline { get; set; }
    public long? OfflineSizeBytes { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ContentRow Content { get; set; } = null!;
    public ContentVersionRow? SourceVersion { get; set; }
    public List<ContentVersionExperienceRow> Experiences { get; set; } = [];
    public List<ContentVersionTagRow> Tags { get; set; } = [];
    public List<ContentVersionPersonRow> People { get; set; } = [];
    public List<ContentVersionSourceRow> Sources { get; set; } = [];
    public List<ContentVersionFollowUpRow> FollowUps { get; set; } = [];
    public List<ContentVersionReferenceRow> References { get; set; } = [];
    public List<ContentVersionMediaRow> Media { get; set; } = [];
}
