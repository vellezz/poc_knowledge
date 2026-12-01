namespace Materials.Shared.Application;

/// <summary>Otwarta transakcja jednostki pracy; zwolnienie bez <see cref="CommitAsync"/> ją cofa.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
