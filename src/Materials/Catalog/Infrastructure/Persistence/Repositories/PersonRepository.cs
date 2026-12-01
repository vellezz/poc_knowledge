using Materials.Catalog.Domain.Persons;
using Microsoft.EntityFrameworkCore;

namespace Materials.Catalog.Infrastructure.Persistence.Repositories;

internal sealed class PersonRepository(CatalogWriteDbContext db) : IPersonRepository
{
    public Task<Person?> FindAsync(string code, string language, CancellationToken ct)
        => DictionaryKeys.TryKey(code, language, out var key, out var lang)
            ? db.People.SingleOrDefaultAsync(p => p.Code == key && p.Language == lang, ct)
            : Task.FromResult<Person?>(null);

    public void Add(Person person) => db.People.Add(person);

    public void Remove(Person person) => db.People.Remove(person);

    public Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct)
    {
        var (code, language) = (person.Code.Value, person.Language);
        return db.ContentVersions.AnyAsync(v =>
            v.Language == language && v.People.Any(p => p.Code == code) && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), ct);
    }
}
