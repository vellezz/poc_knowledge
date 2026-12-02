using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.ContextMap.Features.MyLibrary;

/// <summary>Ulubione (<c>GET /v1/me/favorites</c>), od najnowszego dodania.</summary>
public sealed record GetMyFavorites(ReaderContext Reader, string UserId, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
