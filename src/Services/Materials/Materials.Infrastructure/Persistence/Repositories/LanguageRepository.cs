using Materials.Domain.Codes;
using Materials.Domain.Languages;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class LanguageRepository(MaterialsDbContext db) : ILanguageRepository
{
    public Task<Language?> FindAsync(LanguageCode code, CancellationToken ct) => db.Languages.SingleOrDefaultAsync(l => l.Code == code, ct);

    public void Add(Language language) => db.Languages.Add(language);

    public void Remove(Language language) => db.Languages.Remove(language);

    public async Task<bool> IsInUseAsync(Language language, CancellationToken ct)
    {
        var lang = language.Code;
        // Versions of deleted materials and courses still reference the language row.
        return await db.ContentVersions.IgnoreQueryFilters().AnyAsync(v => v.Language == lang, ct)
               || await db.CourseVersions.IgnoreQueryFilters().AnyAsync(v => v.Language == lang, ct)
               || await db.Tags.AnyAsync(t => t.Language == lang, ct)
               || await db.People.AnyAsync(p => p.Language == lang, ct)
               || await db.Terms.AnyAsync(t => t.Language == lang, ct);
    }

    public async Task<bool> CollationExistsAsync(Collation collation, CancellationToken ct)
    {
        var name = collation.Value;
        return await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.fn_helpcollations() WHERE [name] = {name}")
            .SingleAsync(ct) > 0;
    }
}
