using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Courses.CreateCourse;

[RequiresScope(MaterialsScopes.ContentWrite)]
public sealed record CreateCourse(string? Slug) : ICommand<Result<Guid>>, IRerunnableCommand;
