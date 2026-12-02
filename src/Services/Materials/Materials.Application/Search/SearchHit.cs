namespace Materials.Application.Search;

/// <summary>Trafienie w kolejności trafności. <see cref="Snippet"/> to tekst z HTML-escapowaniem i jedynymi znacznikami <c>&lt;em&gt;…&lt;/em&gt;</c>.</summary>
public sealed record SearchHit(Guid ContentId, string Slug, string Title, string? Snippet);
