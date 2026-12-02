using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContentState;

/// <summary>
/// Stan materiału użytkownika żądania (<c>GET /v1/me/contents/{contentId}/state</c>). Użytkownik z <c>sub</c> tokenu,
/// experience i język — parametry żądania, jakie przyszły (sprawdza je handler).
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record GetMyContentState(string? Experience, string? Language, Guid ContentId) : IRequest<Result<ContentStateDto>>;
