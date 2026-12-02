using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Terms;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class TermRepository(MaterialsWriteDbContext db) : ITermRepository
{
    public Task<Term?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Terms.SingleOrDefaultAsync(t => !t.IsDeleted && t.Code == code && t.Language == language, ct);

    public Task<Term?> FindIncludingDeletedAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Terms.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);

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
