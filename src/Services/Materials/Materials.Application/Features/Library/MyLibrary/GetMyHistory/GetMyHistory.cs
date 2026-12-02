using Materials.Application.Features.Reading;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyHistory;

/// <summary>Historia (<c>GET /v1/me/history?status=started|completed</c>), od najnowszej aktywności.</summary>
public sealed record GetMyHistory(ReaderContext Reader, string UserId, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
