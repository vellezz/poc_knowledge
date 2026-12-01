using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Contents;

/// <summary>
/// Użycia materiału, które blokują jego usunięcie (D11): quizy, które go sprawdzają (odwołanie do quizu w roli
/// <c>checks</c> w niewycofanej wersji materiału), i żywe kursy, w których jest lekcją.
/// </summary>
public sealed record ContentUsage(IReadOnlyCollection<Guid> CheckingQuizIds, IReadOnlyCollection<Guid> LiveCourseIds)
{
    /// <summary>Stany wersji kursu, w których kurs (nieusunięty) trzyma swoje lekcje.</summary>
    public static IReadOnlyList<VersionState> LiveCourseStates { get; } =
        [VersionState.Draft, VersionState.InReview, VersionState.Approved, VersionState.Published];

    /// <summary>Rodzaj i rola odwołania, którym quiz sprawdza materiał.</summary>
    public const ReferenceKind CheckingKind = ReferenceKind.Quiz;

    public const ReferenceRole CheckingRole = ReferenceRole.Checks;

    /// <summary>Odwołania z wersji w tym stanie nie blokują usunięcia.</summary>
    public const VersionState IgnoredVersionState = VersionState.Withdrawn;
}
