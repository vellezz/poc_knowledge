using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SaveCourseVersionCommand(
    [property: Required] string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<CourseModuleItem> Modules);
