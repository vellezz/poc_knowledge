using Media.Application.Security;

namespace Media.Application.Tests.Fakes;

internal sealed class FakeCurrentUser : ICurrentUser
{
    public string? Subject { get; set; } = "redaktor-1";
}
