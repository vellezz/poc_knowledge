using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Materials.Infrastructure.Search.Editorial;

/// <summary>Turns the text typed above a list of the panel into the way the configured engine looks for it.</summary>
internal sealed class EditorialSearch(IOptionsMonitor<EditorialSearchOptions> options, EditorialIndex index, MaterialsDbContext db)
{
    public async Task<TextMatch?> MatchAsync(SubjectKind kind, string? text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var current = options.CurrentValue;
        if (current.Engine == EditorialSearchEngine.Meilisearch) return new TextMatch(null, null, await index.FindAsync(kind, text, current.MaxHits, ct));
        if (current.Engine != EditorialSearchEngine.FullText) return TextMatch.Scanning(text);
        // Text without a single letter or digit means nothing to the full-text index.
        if (FullTextTerm.For(text) is not { } term) return TextMatch.Scanning(text);
        if (!await IndexedAsync(kind, ct)) throw new SearchUnavailableException("Tabela wersji nie ma indeksu pełnotekstowego, a EditorialSearch:Engine = FullText.");
        return new TextMatch(null, term, null);
    }

    // Asked every time: the index may be created on a running server, and the question costs next to nothing.
    private async Task<bool> IndexedAsync(SubjectKind kind, CancellationToken ct)
    {
        var table = db.Model.FindEntityType(kind == SubjectKind.Content ? typeof(ContentVersion) : typeof(CourseVersion))!.GetSchemaQualifiedTableName();
        return await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID({table})").SingleAsync(ct) > 0;
    }
}
