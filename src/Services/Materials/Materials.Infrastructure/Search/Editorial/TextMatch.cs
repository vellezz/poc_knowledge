namespace Materials.Infrastructure.Search.Editorial;

/// <summary>How the text typed in the panel narrows the versions: exactly one of the three is set.</summary>
/// <param name="Scan">The text itself, looked for by the database in every version.</param>
/// <param name="FullText">The condition for the full-text index of SQL Server.</param>
/// <param name="VersionIds">The versions Meilisearch found.</param>
internal sealed record TextMatch(string? Scan, string? FullText, IReadOnlyList<Guid>? VersionIds)
{
    public static TextMatch Scanning(string text) => new(text, null, null);
}
