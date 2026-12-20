using Materials.Application.Features;
using Materials.Domain.Common;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Search.Editorial;

/// <summary>Turns the text typed above a list of the panel into the way the configured engine looks for it.</summary>
internal sealed class EditorialSearch(IOptionsMonitor<EditorialSearchOptions> options, EditorialIndex index)
{
    public async Task<TextMatch?> MatchAsync(SubjectKind kind, string? text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var current = options.CurrentValue;
        if (current.Engine == EditorialSearchEngine.Meilisearch) return new TextMatch(null, null, await index.FindAsync(kind, text, current.MaxHits, ct));
        // Text without a single letter or digit means nothing to the full-text index.
        if (current.Engine == EditorialSearchEngine.FullText && FullTextTerm.For(text) is { } term) return new TextMatch(null, term, null);
        return TextMatch.Scanning(text);
    }
}
