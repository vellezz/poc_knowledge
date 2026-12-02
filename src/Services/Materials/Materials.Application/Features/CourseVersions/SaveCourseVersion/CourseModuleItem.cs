using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.CourseVersions.SaveCourseVersion;

/// <summary>Moduł kursu: tytuł i lekcje jako identyfikatory materiałów (<see cref="Lessons"/>).</summary>
public sealed record CourseModuleItem([property: ContractRequired] string Title, IReadOnlyList<Guid> Lessons);
