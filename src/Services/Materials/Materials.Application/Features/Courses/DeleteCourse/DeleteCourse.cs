using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;

namespace Materials.Application.Features.Courses.DeleteCourse;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record DeleteCourse(Guid CourseId) : ICommand, IRerunnableCommand;
