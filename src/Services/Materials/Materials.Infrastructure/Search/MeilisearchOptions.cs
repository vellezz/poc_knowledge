using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Search;

public sealed class MeilisearchOptions
{
    public const string Section = "Meilisearch";

    [Required]
    public string Url { get; set; } = string.Empty;

    public string? ApiKey { get; set; }

    [RegularExpression("^[A-Za-z0-9_-]*$")]
    public string IndexPrefix { get; set; } = "materials_";

    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan TaskTimeout { get; set; } = TimeSpan.FromSeconds(10);

    [Range(typeof(TimeSpan), "00:00:00.100", "00:05:00")]
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
