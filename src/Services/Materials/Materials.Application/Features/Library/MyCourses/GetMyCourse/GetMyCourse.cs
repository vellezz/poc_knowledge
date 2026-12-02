using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

/// <summary>
/// Kurs użytkownika żądania (<c>GET /v1/me/courses/{courseId}</c>); brak zapisu albo kurs niewidoczny → 404. Użytkownik
/// z <c>sub</c> tokenu, experience i język — parametry żądania, jakie przyszły (sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourse(string? Experience, string? Language, Guid CourseId) : IRequest<Result<MyCourseDto>>;
