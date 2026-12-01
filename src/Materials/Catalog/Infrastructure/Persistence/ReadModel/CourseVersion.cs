using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class CourseVersion : IWorkflowVersion
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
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
    public byte[] RowVersion { get; set; } = [];

    public Course Course { get; set; } = null!;
    public CourseVersion? SourceVersion { get; set; }
    public List<CourseVersionExperience> Experiences { get; set; } = [];
    public List<CourseVersionTag> Tags { get; set; } = [];
    public List<CourseModule> Modules { get; set; } = [];
}
