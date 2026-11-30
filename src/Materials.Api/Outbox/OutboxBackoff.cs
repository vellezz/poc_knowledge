namespace Materials.Api.Outbox;

public static class OutboxBackoff
{
    public static readonly TimeSpan Max = TimeSpan.FromSeconds(60);

    /// <summary>Opóźnienie przed kolejnym przebiegiem: interwał podwajany po każdym kolejnym nieudanym przebiegu, do 60 s.</summary>
    public static TimeSpan Delay(TimeSpan pollInterval, int consecutiveFailures)
    {
        var delay = pollInterval;
        for (var i = 0; i < consecutiveFailures && delay < Max; i++)
            delay *= 2;
        return delay < Max ? delay : Max;
    }
}
