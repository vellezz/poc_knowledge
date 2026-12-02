using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

/// <summary>
/// „Kontynuuj” (<c>GET /v1/me/continue</c>): rozpoczęte, nieukończone, od najnowszej aktywności; bez kursora. Użytkownik
/// z <c>sub</c> tokenu, experience i język — parametry żądania jako kody (<c>null</c>: brak albo zły format; ze słownikami sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyContinue(ExperienceCode? Experience, LanguageCode? Language, int? Limit) : IRequest<Result<MyContentList>>;
