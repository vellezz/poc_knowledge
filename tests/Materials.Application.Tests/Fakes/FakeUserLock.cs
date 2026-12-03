using Materials.Application.Features.Library.Ports;
using Materials.Domain.Library.Common;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeUserLock : IUserLock
{
    public PendingList<UserId> Store { get; } = new();

    public List<UserId> Items => Store.Items;

    public Task TakeAsync(UserId userId, CancellationToken ct)
    {
        Store.Add(userId);
        return Task.CompletedTask;
    }
}
