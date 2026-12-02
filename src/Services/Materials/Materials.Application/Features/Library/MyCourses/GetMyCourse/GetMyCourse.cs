using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

/// <summary>Kurs użytkownika (<c>GET /v1/me/courses/{courseId}</c>); brak zapisu albo kurs niewidoczny → 404.</summary>
public sealed record GetMyCourse(ReaderContext Reader, string UserId, Guid CourseId) : IRequest<Result<MyCourseDto>>;
