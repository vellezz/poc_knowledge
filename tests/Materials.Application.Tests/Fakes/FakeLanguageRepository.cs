using Materials.Domain.Codes;
using Materials.Domain.Languages;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeLanguageRepository : ILanguageRepository
{
    public List<Language> Items { get; } = [];

    public HashSet<Language> InUse { get; } = [];

    /// <summary>Kolacje, które „zna serwer”.</summary>
    public HashSet<string> Collations { get; } = ["Polish_100_CI_AS"];

    public Task<Language?> FindAsync(LanguageCode code, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(l => l.Code == code));

    public void Add(Language language) => Items.Add(language);

    public void Remove(Language language) => Items.Remove(language);

    public Task<bool> IsInUseAsync(Language language, CancellationToken ct) => Task.FromResult(InUse.Contains(language));

    public Task<bool> CollationExistsAsync(Collation collation, CancellationToken ct) => Task.FromResult(Collations.Contains(collation.Value));
}
