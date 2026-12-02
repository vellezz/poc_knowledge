using Materials.Domain.Codes;

namespace Materials.Domain.CourseVersions;

/// <summary>Zweryfikowane dane szkicu kursu: opis, experience, tagi i moduły z lekcjami w kolejności.</summary>
public sealed record CourseRevision(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand, DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<ExperienceCode> Experiences, IReadOnlyList<string> Tags, IReadOnlyList<ModulePlan> Modules);
