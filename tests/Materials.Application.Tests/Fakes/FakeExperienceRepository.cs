using Materials.Domain.Codes;
using Materials.Domain.Experiences;

namespace Materials.Application.Tests.Fakes;

internal sealed class FakeExperienceRepository : IExperienceRepository
{
    public List<Experience> Items { get; } = [];

    public HashSet<Experience> UsedByVersions { get; } = [];

    public Task<Experience?> FindAsync(ExperienceCode code, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(e => e.Code == code));

    public void Add(Experience experience) => Items.Add(experience);

    public void Remove(Experience experience) => Items.Remove(experience);

    public Task<bool> IsUsedByVersionsAsync(Experience experience, CancellationToken ct) => Task.FromResult(UsedByVersions.Contains(experience));
}
