namespace Materials.Activity.Domain.Progress;

/// <summary>Przyrost czasu czytania jednego zdarzenia w sekundach: 0 – <see cref="MaxSeconds"/> (doba).</summary>
public readonly record struct TimeSpentDelta
{
    public const int MaxSeconds = 86_400;

    private TimeSpentDelta(int seconds) => Seconds = seconds;

    public int Seconds { get; }

    public static bool TryCreate(int seconds, out TimeSpentDelta delta)
    {
        delta = seconds is >= 0 and <= MaxSeconds ? new TimeSpentDelta(seconds) : default;
        return seconds is >= 0 and <= MaxSeconds;
    }
}
