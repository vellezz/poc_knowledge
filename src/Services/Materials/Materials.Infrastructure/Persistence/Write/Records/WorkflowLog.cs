using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Write.Records;

/// <summary>Wpis dziennika obiegu: jedna zmiana stanu wersji materiału albo kursu, dopisywana przez jednostkę pracy ze zdarzenia domenowego.</summary>
internal sealed class WorkflowLog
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
