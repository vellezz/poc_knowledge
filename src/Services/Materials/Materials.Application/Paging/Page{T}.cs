namespace Materials.Application.Paging;

/// <summary>Strona listy: pozycje i kursor następnej strony (<c>null</c>, gdy to ostatnia).</summary>
public sealed record Page<T>(IReadOnlyList<T> Items, string? NextCursor);
