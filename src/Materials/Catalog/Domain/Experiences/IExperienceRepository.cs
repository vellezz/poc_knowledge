namespace Materials.Catalog.Domain.Experiences;

/// <summary>Słownik experience. Kod jest porównywany tak, jak porównuje go baza, także gdy pochodzi wprost z adresu żądania.</summary>
public interface IExperienceRepository
{
    /// <summary>Wpis do zmiany (śledzony przez jednostkę pracy) albo <c>null</c>.</summary>
    Task<Experience?> FindAsync(string code, CancellationToken ct);

    void Add(Experience experience);

    void Remove(Experience experience);

    /// <summary>Czy kodu używa jakakolwiek wersja materiału albo kursu.</summary>
    Task<bool> IsUsedByVersionsAsync(Experience experience, CancellationToken ct);
}
