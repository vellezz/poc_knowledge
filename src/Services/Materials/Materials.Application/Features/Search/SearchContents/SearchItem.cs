using Materials.Application.Features.Reading;

namespace Materials.Application.Features.Search.SearchContents;

/// <summary>Pozycja wyniku: streszczenie materiału (jak na listach) i fragment z <c>&lt;em&gt;</c> (albo brak).</summary>
public sealed record SearchItem(ContentSummary Content, string? Snippet);
