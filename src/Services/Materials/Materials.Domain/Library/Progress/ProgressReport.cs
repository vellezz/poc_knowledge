using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Progress;

public sealed record ProgressReport
{
    private ProgressReport(DateTimeOffset at, DateTimeOffset receivedAt, int? percent, int? position, int? timeSpentSeconds)
    {
        At = at;
        ReceivedAt = receivedAt;
        Percent = percent;
        Position = position;
        TimeSpentSeconds = timeSpentSeconds;
    }

    public DateTimeOffset At { get; }

    public DateTimeOffset ReceivedAt { get; }

    public int? Percent { get; }

    public int? Position { get; }

    public int? TimeSpentSeconds { get; }

    public static ProgressReport Opening(DateTimeOffset at, DateTimeOffset receivedAt) => new(at, receivedAt, null, null, null);

    public static Result<ProgressReport> Create(DateTimeOffset at, DateTimeOffset receivedAt, int? percent, int? position, int? timeSpentSeconds)
    {
        if (percent is < 0 or > ContentProgress.MaxPercent) return LibraryErrors.ProgressOutOfRange;
        if (position < 0) return LibraryErrors.ProgressOutOfRange;
        if (timeSpentSeconds is < 0 or > ContentProgress.MaxSecondsPerReport) return LibraryErrors.ProgressOutOfRange;
        return new ProgressReport(at, receivedAt, percent, position, timeSpentSeconds);
    }
}
