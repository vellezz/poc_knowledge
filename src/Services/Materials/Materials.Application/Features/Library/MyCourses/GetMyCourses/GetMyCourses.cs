using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

/// <summary>
/// Kursy użytkownika żądania (<c>GET /v1/me/courses</c>), od najnowszego zapisu. Użytkownik z <c>sub</c> tokenu,
/// experience i język — parametry żądania, jakie przyszły (sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourses(string? Experience, string? Language) : IRequest<Result<MyCourseList>>;
