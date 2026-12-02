namespace Materials.Infrastructure.Outbox;

public static class OutboxBackoff
{
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Bez błędów: skonfigurowany interwał bez zmian. Po kolejnych nieudanych przebiegach interwał jest podwajany,
    /// ale nie więcej niż 60 s (ani więcej niż sam interwał, jeśli ustawiono go powyżej 60 s).
    /// </summary>
    public static TimeSpan Delay(TimeSpan pollInterval, int consecutiveFailures)
    {
        if (consecutiveFailures <= 0)
            return pollInterval;

        var cap = pollInterval > Max ? pollInterval : Max;
        var delay = pollInterval;
        for (var i = 0; i < consecutiveFailures && delay < cap; i++)
            delay *= 2;
        return delay < cap ? delay : cap;
    }
}
