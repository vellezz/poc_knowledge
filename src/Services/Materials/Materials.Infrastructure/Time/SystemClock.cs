using Materials.Application.BuildingBlocks.Time;

namespace Materials.Infrastructure.Time;

/// <summary>Zegar przypadków użycia oparty na <see cref="TimeProvider"/> hosta (testy podmieniają dostawcę czasu).</summary>
internal sealed class SystemClock(TimeProvider time) : IClock
{
    public DateTimeOffset UtcNow => time.GetUtcNow();
}
