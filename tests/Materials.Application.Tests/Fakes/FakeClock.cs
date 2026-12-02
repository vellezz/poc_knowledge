using Materials.Application.BuildingBlocks.Time;

namespace Materials.Application.Tests.Fakes;

/// <summary>Zegar zatrzymany w podanej chwili.</summary>
internal sealed class FakeClock : IClock
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 2, 9, 0, 0, TimeSpan.Zero);

    public DateTimeOffset UtcNow { get; set; } = T0;
}
