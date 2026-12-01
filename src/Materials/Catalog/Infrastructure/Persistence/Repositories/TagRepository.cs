using Materials.Catalog.Domain.Tags;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class TagRepository(CatalogWriteDbContext db) : ITagRepository
{
    public Task<Tag?> FindAsync(string code, string language, CancellationToken ct)
        => DictionaryKeys.TryKey(code, language, out var key, out var lang)
            ? db.Tags.SingleOrDefaultAsync(t => t.Code == key && t.Language == lang, ct)
            : Task.FromResult<Tag?>(null);

    public void Add(Tag tag) => db.Tags.Add(tag);

    public void Remove(Tag tag) => db.Tags.Remove(tag);

    public Task<bool> IsUsedByLiveContentAsync(Tag tag, CancellationToken ct)
    {
        var (code, language) = (tag.Code.Value, tag.Language);
        return db.ContentVersions.AnyAsync(v =>
            v.Language == language && v.Tags.Any(t => t.Code == code) && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), ct);
    }
}
