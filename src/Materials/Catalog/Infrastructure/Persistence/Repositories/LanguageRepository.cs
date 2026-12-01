using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Languages;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class LanguageRepository(CatalogWriteDbContext db) : ILanguageRepository
{
    public Task<Language?> FindAsync(string code, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return Task.FromResult<Language?>(null);
        }

        var key = LanguageCode.FromTrusted(code);
        return db.Languages.SingleOrDefaultAsync(l => l.Code == key, ct);
    }

    public void Add(Language language) => db.Languages.Add(language);

    public void Remove(Language language) => db.Languages.Remove(language);

    /// <summary>Kolejno: wersje materiałów, wersje kursów, tagi, osoby, nieusunięte pojęcia; pierwsze trafienie kończy sprawdzanie.</summary>
    public async Task<bool> IsInUseAsync(Language language, CancellationToken ct)
    {
        var lang = language.Code;
        return await db.ContentVersions.AnyAsync(v => v.Language == lang, ct)
               || await db.CourseVersions.AnyAsync(v => v.Language == lang, ct)
               || await db.Tags.AnyAsync(t => t.Language == lang, ct)
               || await db.People.AnyAsync(p => p.Language == lang, ct)
               || await db.Terms.AnyAsync(t => !t.IsDeleted && t.Language == lang, ct);
    }

    public async Task<bool> CollationExistsAsync(Collation collation, CancellationToken ct)
    {
        var name = collation.Value;
        return await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.fn_helpcollations() WHERE [name] = {name}")
            .SingleAsync(ct) > 0;
    }
}
