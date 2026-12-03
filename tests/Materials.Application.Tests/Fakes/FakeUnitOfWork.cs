using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<string> Log { get; } = [];

    public Queue<Exception> SaveFailures { get; } = new();

    public bool HasActiveTransaction { get; set; }

    public List<Action> Saving { get; } = [];

    public List<Action> Discarding { get; } = [];

    public async Task<TResult> ExecuteWithRetryAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken ct)
    {
        try
        {
            return await operation(ct);
        }
        catch (TransientFaultException)
        {
            return await operation(ct);
        }
    }

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
    {
        Log.Add("begin");
        return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(Log));
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        Log.Add("save");
        if (SaveFailures.TryDequeue(out var failure))
            throw failure;
        Saving.ForEach(save => save());
        return Task.CompletedTask;
    }

    public void DiscardChanges()
    {
        Log.Add("discard");
        Discarding.ForEach(discard => discard());
    }
}
