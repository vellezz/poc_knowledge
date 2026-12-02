using Materials.Application.BuildingBlocks;
using Materials.Domain.Workflow.Events;
using Materials.Infrastructure.Persistence.Write.Records;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Dziennik obiegu: każda zmiana stanu wersji (<see cref="VersionStateChanged"/>) dopisuje wiersz <see cref="WorkflowLog"/>
/// w tej samej jednostce pracy co zmiana wersji.
/// </summary>
internal sealed class WorkflowLogHandler(MaterialsWriteDbContext db) : IDomainEventHandler<VersionStateChanged>
{
    public Task HandleAsync(VersionStateChanged change, CancellationToken ct)
    {
        db.WorkflowLogs.Add(new WorkflowLog
        {
            Id = Guid.CreateVersion7(), VersionId = change.VersionId, SubjectKind = change.Subject,
            FromState = change.From, ToState = change.To, UserId = change.UserId, At = change.OccurredAt, Comment = change.Comment,
        });
        return Task.CompletedTask;
    }
}
