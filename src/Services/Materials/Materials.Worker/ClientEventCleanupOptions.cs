using System.ComponentModel.DataAnnotations;

namespace Materials.Worker;

public sealed class ClientEventCleanupOptions
{
    public const string Section = "ClientEventCleanup";

    /// <summary>How long the identifier of an event from a phone is remembered, so that the same event sent again is not counted twice.</summary>
    [Range(typeof(TimeSpan), "1.00:00:00", "3650.00:00:00")]
    public TimeSpan KeepFor { get; set; } = TimeSpan.FromDays(90);

    /// <summary>How often the old identifiers are removed.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromDays(1);

    /// <summary>How many identifiers go in one statement, so that the table is never locked for long.</summary>
    [Range(1, 100_000)]
    public int BatchSize { get; set; } = 5000;
}
