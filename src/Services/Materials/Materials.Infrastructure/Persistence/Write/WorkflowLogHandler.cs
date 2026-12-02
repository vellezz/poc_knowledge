using Materials.Application.BuildingBlocks;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Infrastructure.Persistence.Write;

/// <summary>
/// Dziennik obiegu: każda zmiana stanu wersji (<see cref="VersionStateChanged"/>) dopisuje wiersz <see cref="WorkflowLog"/>
/// w tej samej jednostce pracy co zmiana wersji.
/// </summary>
internal sealed class WorkflowLogHandler(MaterialsWriteDbContext db) : IDomainEventHandler<VersionStateChanged>
{
    public Task HandleAsync(VersionStateChanged change, CancellationToken ct)
    {
        db.WorkflowLogs.Add(WorkflowLog.Of(change));
        return Task.CompletedTask;
    }
}
