using Materials.Catalog.Application.Reading;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Application.Search;

/// <summary>Pozycja wyniku: streszczenie materiału (jak na listach) i fragment z <c>&lt;em&gt;</c> (albo brak).</summary>
public sealed record SearchItem(ContentSummary Content, string? Snippet);
