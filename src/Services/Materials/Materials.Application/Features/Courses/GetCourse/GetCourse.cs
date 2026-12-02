using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.GetCourse;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetCourse(Guid CourseId) : IRequest<Result<CoursesCourseDetail>>;
