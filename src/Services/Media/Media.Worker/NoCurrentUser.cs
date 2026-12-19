using Media.Application.Security;

namespace Media.Worker;

internal sealed class NoCurrentUser : ICurrentUser
{
    public string? Subject => null;
}
