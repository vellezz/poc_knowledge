namespace Materials.Application.Tests.Fakes;

internal sealed class FakeClock : TimeProvider
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => T0;
}
