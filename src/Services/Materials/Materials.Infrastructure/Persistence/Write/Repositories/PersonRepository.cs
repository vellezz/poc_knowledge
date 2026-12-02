using Materials.Domain.Codes;
using Materials.Domain.Persons;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class PersonRepository(MaterialsWriteDbContext db) : IPersonRepository
{
    public Task<Person?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => db.People.SingleOrDefaultAsync(p => p.Code == code && p.Language == language, ct);

    public void Add(Person person) => db.People.Add(person);

    public void Remove(Person person) => db.People.Remove(person);

    public Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct)
    {
        var (code, language) = (person.Code.Value, person.Language);
        return db.ContentVersions.AnyAsync(v =>
            v.Language == language && v.People.Any(p => p.Code == code) && db.Contents.Any(c => c.Id == v.ContentId && !c.IsDeleted), ct);
    }
}
