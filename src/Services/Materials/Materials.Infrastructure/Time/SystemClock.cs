using Materials.Application.BuildingBlocks.Time;

namespace Materials.Infrastructure.Time;

internal sealed class SystemClock(TimeProvider time) : IClock
{
    public DateTimeOffset UtcNow => time.GetUtcNow();
}
