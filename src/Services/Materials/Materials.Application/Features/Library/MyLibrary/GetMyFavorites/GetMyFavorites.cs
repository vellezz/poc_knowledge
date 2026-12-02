using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyFavorites;

/// <summary>
/// Ulubione (<c>GET /v1/me/favorites</c>), od najnowszego dodania. Użytkownik z <c>sub</c> tokenu, experience i język —
/// parametry żądania jako kody (<c>null</c>: brak albo zły format; ze słownikami sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyFavorites(ExperienceCode? Experience, LanguageCode? Language, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
