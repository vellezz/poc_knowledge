using Materials.Domain.Codes;
using Materials.Domain.Persons;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakePersonRepository : IPersonRepository
{
    public List<Person> Items { get; } = [];

    public HashSet<Person> UsedByLiveContent { get; } = [];

    public Task<Person?> FindAsync(DictionaryCode code, LanguageCode language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(p => p.Code == code && p.Language == language));

    public void Add(Person person) => Items.Add(person);

    public void Remove(Person person) => Items.Remove(person);

    public Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct) => Task.FromResult(UsedByLiveContent.Contains(person));
}
