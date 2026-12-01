using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class ContentVersion : IWorkflowVersion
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

    public Content Content { get; set; } = null!;
    public ContentVersion? SourceVersion { get; set; }
    public List<ContentVersionExperience> Experiences { get; set; } = [];
    public List<ContentVersionTag> Tags { get; set; } = [];
    public List<ContentVersionPerson> People { get; set; } = [];
    public List<ContentVersionSource> Sources { get; set; } = [];
    public List<ContentVersionFollowUp> FollowUps { get; set; } = [];
    public List<ContentVersionReference> References { get; set; } = [];
    public List<ContentVersionMedia> Media { get; set; } = [];
}
