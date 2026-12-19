using System.ComponentModel.DataAnnotations;

namespace Media.Infrastructure.Conversion;

public sealed class WorkerOptions
{
    public const string Section = "Worker";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan StatusCheckInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>After the first failed attempt; every next one waits twice as long.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(1);

    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 5;

    public TimeSpan ConversionTimeout { get; set; } = TimeSpan.FromMinutes(30);

    internal bool AreTimesPositive => new[] { PollInterval, StatusCheckInterval, RetryDelay, ConversionTimeout }.All(t => t > TimeSpan.Zero);
}
