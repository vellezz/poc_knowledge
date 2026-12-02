using Materials.Domain.Persons;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakePersonRepository : IPersonRepository
{
    public List<Person> Items { get; } = [];

    public HashSet<Person> UsedByLiveContent { get; } = [];

    public Task<Person?> FindAsync(string code, string language, CancellationToken ct)
        => Task.FromResult(Items.SingleOrDefault(p => p.Code.Value == code && p.Language.Value == language));

    public void Add(Person person) => Items.Add(person);

    public void Remove(Person person) => Items.Remove(person);

    public Task<bool> IsUsedByLiveContentAsync(Person person, CancellationToken ct) => Task.FromResult(UsedByLiveContent.Contains(person));
}
