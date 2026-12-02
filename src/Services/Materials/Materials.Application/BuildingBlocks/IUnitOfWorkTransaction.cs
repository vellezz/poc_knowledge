namespace Materials.Application.BuildingBlocks;

/// <summary>Otwarta transakcja jednostki pracy; zwolnienie bez <see cref="CommitAsync"/> ją cofa.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct);
}
