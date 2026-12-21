using System.ComponentModel.DataAnnotations;

namespace Materials.Worker;

public sealed class BinCleanupOptions
{
    public const string Section = "BinCleanup";

    /// <summary>How long a deleted material or course waits in the bin before it is removed for good.</summary>
    [Range(typeof(TimeSpan), "1.00:00:00", "3650.00:00:00")]
    public TimeSpan KeepFor { get; set; } = TimeSpan.FromDays(30);

    /// <summary>How often the bin is looked through.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "30.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromDays(1);

    /// <summary>How many courses and how many materials go in one round.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; set; } = 100;
}
