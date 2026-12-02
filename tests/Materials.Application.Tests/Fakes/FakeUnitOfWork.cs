using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

/// <summary>Jednostka pracy zapisująca kolejność wywołań; kolejne zapisy mogą rzucić podane wyjątki (przegrane wyścigi).</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<string> Log { get; } = [];

    /// <summary>Wyjątki kolejnych zapisów; po wyczerpaniu zapis się udaje.</summary>
    public Queue<Exception> SaveFailures { get; } = new();

    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken ct)
    {
        Log.Add("begin");
        return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(Log));
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        Log.Add("save");
        return SaveFailures.TryDequeue(out var failure) ? throw failure : Task.CompletedTask;
    }

    public void DiscardChanges() => Log.Add("discard");
}
