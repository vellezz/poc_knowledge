using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContentState;

/// <summary>Stan materiału (<c>GET /v1/me/contents/{contentId}/state</c>).</summary>
public sealed record GetMyContentState(ReaderContext Reader, string UserId, Guid ContentId) : IRequest<Result<ContentStateDto>>;
