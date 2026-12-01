using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Moduł kursu: tytuł i lekcje jako identyfikatory materiałów (<see cref="Lessons"/>).</summary>
public sealed record CourseModuleItem([property: ContractRequired] string Title, IReadOnlyList<Guid> Lessons);
