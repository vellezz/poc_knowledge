using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>
/// Pełny stan szkicu wersji kursu wysyłany przez panel. Kolejność tablic to <c>Order</c>:
/// modułów w kursie i lekcji w module.
/// </summary>
public sealed record SaveCourseVersionCommand(
    [property: ContractRequired] string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<CourseModuleItem> Modules);
