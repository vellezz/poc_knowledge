namespace Materials.Application.Search;

public sealed record SearchHit(Guid ContentId, string Slug, string Title, string? Snippet);
