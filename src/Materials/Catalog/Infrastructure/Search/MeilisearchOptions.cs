using System.ComponentModel.DataAnnotations;

namespace Materials.Catalog.Infrastructure.Search;

/// <summary>Sekcja konfiguracji <c>Meilisearch</c>.</summary>
public sealed class MeilisearchOptions
{
    public const string Section = "Meilisearch";

    [Required]
    public string Url { get; set; } = string.Empty;

    public string? ApiKey { get; set; }

    /// <summary>Nazwa indeksu to prefiks + kod języka.</summary>
    [RegularExpression("^[A-Za-z0-9_-]*$")]
    public string IndexPrefix { get; set; } = "contents_";

    /// <summary>Ile najdłużej czekać, aż silnik zastosuje zmianę indeksu (zadanie).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")]
    public TimeSpan TaskTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Limit czasu pojedynczego żądania HTTP do silnika.</summary>
    [Range(typeof(TimeSpan), "00:00:00.100", "00:05:00")]
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);
}
