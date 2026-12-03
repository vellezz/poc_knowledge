namespace Materials.Application.BuildingBlocks;

public interface IUnitOfWork
{
    bool HasActiveTransaction { get; }

    /// <summary>
    /// Runs the operation again when the store reports a transient fault (deadlock victim, dropped connection),
    /// so the operation must begin its own transaction and must not rely on state from a failed run.
    /// </summary>
    Task<TResult> ExecuteWithRetryAsync<TResult>(Func<CancellationToken, Task<TResult>> operation, CancellationToken ct);

    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct);

    Task SaveChangesAsync(CancellationToken ct);

    void DiscardChanges();
}
