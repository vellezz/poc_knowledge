using Materials.Domain.Library.Common;

namespace Materials.Application.Features.Library.Ports;

// A use case that changes several aggregates of one user (progress, quiz completions, course completion) takes the lock first,
// so two such use cases for the same user never decide on each other's stale data.
public interface IUserLock
{
    Task TakeAsync(UserId userId, CancellationToken ct);
}
