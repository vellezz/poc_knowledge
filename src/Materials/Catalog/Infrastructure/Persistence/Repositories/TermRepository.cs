using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Terms;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class TermRepository(CatalogWriteDbContext db) : ITermRepository
{
    public Task<Term?> FindAsync(string code, string language, CancellationToken ct)
        => DictionaryKeys.TryKey(code, language, out var key, out var lang)
            ? db.Terms.SingleOrDefaultAsync(t => !t.IsDeleted && t.Code == key && t.Language == lang, ct)
            : Task.FromResult<Term?>(null);

    public Task<Term?> FindIncludingDeletedAsync(string code, string language, CancellationToken ct)
        => DictionaryKeys.TryKey(code, language, out var key, out var lang)
            ? db.Terms.SingleOrDefaultAsync(t => t.Code == key && t.Language == lang, ct)
            : Task.FromResult<Term?>(null);

    public void Add(Term term) => db.Terms.Add(term);

    public Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct)
    {
        var (code, language) = (term.Code.Value, term.Language);
        return db.ContentVersions.AnyAsync(v =>
            v.Language == language && v.State == VersionState.Published
            && v.References.Any(r => r.Kind == ReferenceKind.Term && r.Code == code)
            && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), ct);
    }
}
