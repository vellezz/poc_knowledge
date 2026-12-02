using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

/// <summary>
/// Jednostka pracy zapisująca kolejność wywołań; kolejne zapisy mogą rzucić podane wyjątki (przegrane wyścigi). Atrapy
/// repozytoriów biblioteki przenoszą przy zapisie dodane agregaty do zapisanych, a przy porzuceniu je zapominają
/// (<see cref="Saving"/>, <see cref="Discarding"/>).
/// </summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<string> Log { get; } = [];

    /// <summary>Wyjątki kolejnych zapisów; po wyczerpaniu zapis się udaje.</summary>
    public Queue<Exception> SaveFailures { get; } = new();

    /// <summary>Czy komenda działa w transakcji konsumenta magistrali (otwartej przez kogoś innego).</summary>
    public bool HasActiveTransaction { get; set; }

    public List<Action> Saving { get; } = [];

    public List<Action> Discarding { get; } = [];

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
