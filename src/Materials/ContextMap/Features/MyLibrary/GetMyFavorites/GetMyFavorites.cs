using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.ContextMap.Features.MyLibrary;

/// <summary>Ulubione (<c>GET /v1/me/favorites</c>), od najnowszego dodania.</summary>
public sealed record GetMyFavorites(ReaderContext Reader, string UserId, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
