namespace Materials.Domain.Library.Progress;

public sealed record ProgressReport(DateTimeOffset At, DateTimeOffset ReceivedAt, int? Percent, int? Position, int? TimeSpentSeconds)
{
    public static ProgressReport Opening(DateTimeOffset at, DateTimeOffset receivedAt) => new(at, receivedAt, null, null, null);
}
