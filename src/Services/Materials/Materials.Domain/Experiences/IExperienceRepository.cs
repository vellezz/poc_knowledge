using Materials.Domain.Codes;

namespace Materials.Domain.Experiences;

public interface IExperienceRepository
{
    Task<Experience?> FindAsync(ExperienceCode code, CancellationToken ct);

    void Add(Experience experience);

    void Remove(Experience experience);

    Task<bool> IsUsedByVersionsAsync(Experience experience, CancellationToken ct);
}
