namespace Materials.Activity.Domain.Common;

/// <summary>Materiał albo kurs przypisany do experience czytelnika (kody porównywane dokładnie).</summary>
public static class ExperienceAudience
{
    public static bool Includes(IEnumerable<string> experiences, string experience) => experiences.Contains(experience, StringComparer.Ordinal);
}
