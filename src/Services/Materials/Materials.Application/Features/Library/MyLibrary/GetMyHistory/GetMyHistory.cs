using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyHistory;

/// <summary>
/// Historia (<c>GET /v1/me/history?status=started|completed</c>), od najnowszej aktywności. Użytkownik z <c>sub</c>
/// tokenu, experience i język — parametry żądania, jakie przyszły (sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyHistory(string? Experience, string? Language, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
