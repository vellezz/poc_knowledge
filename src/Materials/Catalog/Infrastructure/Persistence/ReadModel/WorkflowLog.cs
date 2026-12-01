using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class WorkflowLog
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public SubjectKind SubjectKind { get; set; }
    public VersionState? FromState { get; set; }
    public VersionState ToState { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset At { get; set; }
    public string? Comment { get; set; }
}
