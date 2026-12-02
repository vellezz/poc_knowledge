using Materials.Domain.Codes;
using Materials.Domain.Tags;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class TagRepository(MaterialsWriteDbContext db) : ITagRepository
{
    public Task<Tag?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Tags.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);

    public void Add(Tag tag) => db.Tags.Add(tag);

    public void Remove(Tag tag) => db.Tags.Remove(tag);

    public Task<bool> IsUsedByLiveContentAsync(Tag tag, CancellationToken ct)
    {
        var (code, language) = (tag.Code.Value, tag.Language);
        return db.ContentVersions.AnyAsync(v =>
            v.Language == language && v.Tags.Any(t => t.Code == code) && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), ct);
    }
}
