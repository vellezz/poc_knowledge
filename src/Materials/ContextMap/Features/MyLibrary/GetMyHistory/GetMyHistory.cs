using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.ContextMap.Features.MyLibrary;

/// <summary>Historia (<c>GET /v1/me/history?status=started|completed</c>), od najnowszej aktywności.</summary>
public sealed record GetMyHistory(ReaderContext Reader, string UserId, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
