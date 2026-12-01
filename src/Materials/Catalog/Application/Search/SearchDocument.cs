namespace Materials.Catalog.Application.Search;

/// <summary>
/// Dokument wyszukiwania: opublikowana wersja materiału w jednym języku. Tylko pola przeszukiwane i filtrowane —
/// bez markdownu, mediów i identyfikatorów zewnętrznych. <see cref="TagNames"/> są w języku dokumentu.
/// </summary>
public sealed record SearchDocument(Guid ContentId, string Language, string Slug, string Type, string Title,
    string? Summary, IReadOnlyList<string> TagNames, IReadOnlyList<string> TagCodes, string BodyText,
    IReadOnlyList<string> Experiences, string? Level, string? AgeBand, long PublishedAtUnix);
