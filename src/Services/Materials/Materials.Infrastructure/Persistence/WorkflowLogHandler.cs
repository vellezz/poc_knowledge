using Materials.Application.BuildingBlocks;
using Materials.Domain.Workflow;
using Materials.Domain.Workflow.Events;

namespace Materials.Infrastructure.Persistence;

internal sealed class WorkflowLogHandler(MaterialsDbContext db) : IDomainEventHandler<VersionStateChanged>
{
    public Task HandleAsync(VersionStateChanged change, CancellationToken ct)
    {
        db.WorkflowLogs.Add(WorkflowLog.Of(change));
        return Task.CompletedTask;
    }
}
