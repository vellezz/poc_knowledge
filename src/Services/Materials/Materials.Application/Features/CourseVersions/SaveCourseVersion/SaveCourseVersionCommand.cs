using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>
/// Pełny stan szkicu wersji kursu wysyłany przez panel. Kolejność tablic to <c>Order</c>:
/// modułów w kursie i lekcji w module.
/// </summary>
public sealed record SaveCourseVersionCommand(
    [property: ContractRequired] string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<CourseModuleItem> Modules);
