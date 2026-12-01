namespace Materials.Catalog.Application.Courses;

/// <summary>
/// Pełny stan szkicu wersji kursu wysyłany przez panel. Kolejność tablic to <c>Order</c>:
/// modułów w kursie i lekcji w module.
/// </summary>
public sealed record SaveCourseVersionCommand(
    string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<CourseModuleItem> Modules);

/// <summary>Moduł kursu: tytuł i lekcje jako identyfikatory materiałów (<see cref="Lessons"/>).</summary>
public sealed record CourseModuleItem(string Title, IReadOnlyList<Guid> Lessons);
