using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Courses.DeleteCourse;

/// <summary>Miękkie usunięcie kursu (<c>DELETE /v1/editorial/courses/{id}</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record DeleteCourse(Guid CourseId) : ICommand, IRerunnableCommand;
