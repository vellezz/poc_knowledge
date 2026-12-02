using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

public sealed record SaveCourseVersionCommand(
    [property: ContractRequired] string Title, string? Summary, int? DurationSec, string? Level, string? AgeBand,
    DateOnly? ReviewDueAt, bool IsMajorChange,
    IReadOnlyList<string> Experiences, IReadOnlyList<string> Tags,
    IReadOnlyList<CourseModuleItem> Modules);
