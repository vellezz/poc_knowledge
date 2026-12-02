using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyCourses.GetMyCourses;

/// <summary>
/// Kursy użytkownika żądania (<c>GET /v1/me/courses</c>), od najnowszego zapisu. Użytkownik z <c>sub</c> tokenu,
/// experience i język — parametry żądania jako kody (<c>null</c>: brak albo zły format; ze słownikami sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyCourses(ExperienceCode? Experience, LanguageCode? Language) : IRequest<Result<MyCourseList>>;
