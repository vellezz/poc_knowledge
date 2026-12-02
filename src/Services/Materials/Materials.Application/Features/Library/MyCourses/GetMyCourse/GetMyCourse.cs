using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourse;

/// <summary>
/// Kurs użytkownika żądania (<c>GET /v1/me/courses/{courseId}</c>); brak zapisu albo kurs niewidoczny → 404. Użytkownik
/// z <c>sub</c> tokenu, experience i język — parametry żądania jako kody (<c>null</c>: brak albo zły format; ze słownikami sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourse(ExperienceCode? Experience, LanguageCode? Language, Guid CourseId) : IRequest<Result<MyCourseDto>>;
