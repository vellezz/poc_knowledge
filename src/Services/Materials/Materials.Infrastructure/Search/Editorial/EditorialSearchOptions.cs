using System.ComponentModel.DataAnnotations;

namespace Materials.Infrastructure.Search.Editorial;

/// <summary>What looks for the text typed above the lists of the panel.</summary>
public enum EditorialSearchEngine
{
    /// <summary>The database reads every version; needs nothing, good for a small catalogue and for tests.</summary>
    Scan,

    /// <summary>The full-text index of SQL Server; the server has to have the feature and the migration that creates the index.</summary>
    FullText,

    /// <summary>An index in Meilisearch, which the worker keeps up with the versions.</summary>
    Meilisearch,
}

public sealed class EditorialSearchOptions
{
    public const string Section = "EditorialSearch";

    public EditorialSearchEngine Engine { get; set; } = EditorialSearchEngine.Scan;

    /// <summary>How often the worker sends changed versions to Meilisearch; a saved draft is found at most this much later.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan SyncInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How many versions of each kind go to Meilisearch in one round.</summary>
    [Range(1, 1000)]
    public int BatchSize { get; set; } = 200;

    /// <summary>How many versions Meilisearch may return for one text; what is beyond it is not on the list.</summary>
    [Range(1, 1000)]
    public int MaxHits { get; set; } = 1000;

    /// <summary>How often the worker takes out of Meilisearch the versions that no longer exist.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "7.00:00:00")]
    public TimeSpan PruneInterval { get; set; } = TimeSpan.FromHours(1);
}
