namespace Materials.IntegrationTests.Infrastructure;

internal sealed class TestWorkerIdentity
{
    public bool IsSystem { get; private set; }

    public void UseSystem() => IsSystem = true;
}
