using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Search.SearchContents;

public sealed record SearchItem(ContentSummary Content, string? Snippet);
