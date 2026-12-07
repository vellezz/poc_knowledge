namespace Media.Application.Tests.Fakes;

internal sealed class FakeClock : TimeProvider
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => T0;
}
