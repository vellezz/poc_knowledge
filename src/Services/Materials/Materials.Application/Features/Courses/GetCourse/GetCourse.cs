using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.GetCourse;

public sealed record GetCourse(Guid CourseId) : IRequest<Result<CoursesCourseDetail>>;
