using Materials.Domain.Codes;
using Materials.Domain.Tags;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Repositories;

internal sealed class TagRepository(MaterialsDbContext db) : ITagRepository
{
    public Task<Tag?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.Tags.SingleOrDefaultAsync(t => t.Code == code && t.Language == language, ct);

    public void Add(Tag tag) => db.Tags.Add(tag);

    public void Remove(Tag tag) => db.Tags.Remove(tag);

    public async Task<bool> IsUsedByLiveVersionAsync(Tag tag, CancellationToken ct)
    {
        var (code, language) = (tag.Code, tag.Language);
        return await db.ContentVersions.AnyAsync(v => v.Language == language && v.Tags.Any(t => t.Code == code), ct)
               || await db.CourseVersions.AnyAsync(v => v.Language == language && v.Tags.Any(t => t.Code == code), ct);
    }
}
