using Materials.Domain.Codes;

namespace Materials.Domain.Persons;

public interface IPersonRepository
{
    Task<Person?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct);

    void Add(Person person);

    void Remove(Person person);

    Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct);
}
