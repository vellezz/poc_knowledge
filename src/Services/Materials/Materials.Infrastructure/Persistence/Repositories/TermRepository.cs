using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Terms;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class TermRepository(MaterialsDbContext db) : ITermRepository
{
    public Task<Term?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Terms.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);

    public Task<Term?> FindIncludingDeletedAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Terms.IgnoreQueryFilters().SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);

    public void Add(Term term) => db.Terms.Add(term);

    public async Task<bool> IsUsedByPublishedVersionAsync(Term term, CancellationToken ct)
    {
        var (code, language) = (term.Code.Value, term.Language);
        return await db.ContentVersions.AnyAsync(v =>
                   v.Language == language && v.State == VersionState.Published
                   && v.References.Any(r => r.Kind == ReferenceKind.Term && r.Code == code), ct)
               || await db.CourseVersions.AnyAsync(v =>
                   v.Language == language && v.State == VersionState.Published
                   && v.References.Any(r => r.Kind == ReferenceKind.Term && r.Code == code), ct);
    }
}
