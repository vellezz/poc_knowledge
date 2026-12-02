using Materials.Domain.Codes;

namespace Materials.Domain.Experiences;

/// <summary>Słownik experience.</summary>
public interface IExperienceRepository
{
    /// <summary>Wpis do zmiany (śledzony przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Experience?> FindAsync(ExperienceCode code, CancellationToken ct);

    void Add(Experience experience);

    void Remove(Experience experience);

    /// <summary>Czy kodu używa jakakolwiek wersja materiału albo kursu.</summary>
    Task<bool> IsUsedByVersionsAsync(Experience experience, CancellationToken ct);
}
