using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

/// <summary>Kursy użytkownika (<c>GET /v1/me/courses</c>), od najnowszego zapisu.</summary>
public sealed record GetMyCourses(ReaderContext Reader, string UserId) : IRequest<Result<MyCourseList>>;
