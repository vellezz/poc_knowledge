using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class CourseVersionRow : IWorkflowVersion
{
    public Guid Id { get; set; }
    public Guid CourseId { get; set; }
    public LanguageCode Language { get; set; }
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
}
