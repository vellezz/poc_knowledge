using Materials.Catalog.Domain.Courses;
namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>Zweryfikowane dane szkicu kursu: opis, experience, tagi i moduły z lekcjami w kolejności.</summary>
public sealed record CourseRevision(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand, DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<ModulePlan> Modules);
