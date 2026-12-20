using System.ComponentModel.DataAnnotations;

namespace Materials.Worker;

public sealed class ScheduledPublicationOptions
{
    public const string Section = "ScheduledPublication";

    /// <summary>How often the worker looks for planned publications whose time has come; a version appears at most this much late.</summary>
    [Range(typeof(TimeSpan), "00:00:05", "01:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How many versions of each kind are published in one round.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; set; } = 50;
}
