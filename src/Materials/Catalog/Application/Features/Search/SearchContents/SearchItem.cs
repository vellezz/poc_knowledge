using Materials.Catalog.Application.Features.Reading;

namespace Materials.Catalog.Application.Features.Search;

/// <summary>Pozycja wyniku: streszczenie materiału (jak na listach) i fragment z <c>&lt;em&gt;</c> (albo brak).</summary>
public sealed record SearchItem(ContentSummary Content, string? Snippet);
