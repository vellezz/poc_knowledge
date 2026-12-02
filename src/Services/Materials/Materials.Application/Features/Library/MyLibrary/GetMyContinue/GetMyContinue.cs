using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

/// <summary>
/// „Kontynuuj” (<c>GET /v1/me/continue</c>): rozpoczęte, nieukończone, od najnowszej aktywności; bez kursora. Użytkownik
/// z <c>sub</c> tokenu, experience i język — parametry żądania, jakie przyszły (sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyContinue(string? Experience, string? Language, int? Limit) : IRequest<Result<MyContentList>>;
