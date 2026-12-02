using Materials.Application.BuildingBlocks;

namespace Materials.Application.Tests.Fakes;

/// <summary>Transakcja zapisująca zatwierdzenie albo wycofanie (zwolnienie bez zatwierdzenia) do dziennika.</summary>
internal sealed class FakeTransaction(List<string> log) : IUnitOfWorkTransaction
{
    private bool _committed;

    public Task CommitAsync(CancellationToken ct)
    {
        _committed = true;
        log.Add("commit");
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (!_committed)
        {
            log.Add("rollback");
        }

        return ValueTask.CompletedTask;
    }
}
