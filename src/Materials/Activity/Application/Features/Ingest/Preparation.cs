using Materials.Activity.Domain.CatalogView;

namespace Materials.Activity.Application.Features.Ingest;

/// <summary>
/// Wynik sprawdzenia: powód pominięcia albo gotowość — z faktami wersji materiału albo kursu, gdy typ ich potrzebuje,
/// oraz tym, czy zdarzenie blokuje otwarte zapisy użytkownika na początku transakcji (<see cref="LockEnrollments"/>).
/// </summary>
internal sealed record Preparation(string? IgnoredReason, VersionFacts? Version = null, CourseFacts? Course = null)
{
    public static readonly Preparation Ready = new((string?)null);

    /// <summary>Użytkownik ma otwarte zapisy na kursy: transakcja blokuje je wszystkie, zanim zmieni stan materiału.</summary>
    public bool LockEnrollments { get; init; }

    public static Preparation Ignore(string reason) => new(reason);

    public static Preparation For(VersionFacts version) => new(null, version);

    public static Preparation For(CourseFacts course) => new(null, Course: course);
}
