using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.ContextMap.Features.MyCourses;

/// <summary>Kursy użytkownika (<c>GET /v1/me/courses</c>), od najnowszego zapisu.</summary>
public sealed record GetMyCourses(ReaderContext Reader, string UserId) : IRequest<Result<MyCourseList>>;
