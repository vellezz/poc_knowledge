using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.ContextMap.Features.MyCourses;

/// <summary>Kurs użytkownika (<c>GET /v1/me/courses/{courseId}</c>); brak zapisu albo kurs niewidoczny → 404.</summary>
public sealed record GetMyCourse(ReaderContext Reader, string UserId, Guid CourseId) : IRequest<Result<MyCourseDto>>;
