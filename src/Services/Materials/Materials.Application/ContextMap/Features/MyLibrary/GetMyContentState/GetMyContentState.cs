using Materials.Application.Features.Reading;
using Materials.Application.Library.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.ContextMap.Features.MyLibrary;

/// <summary>Stan materiału (<c>GET /v1/me/contents/{contentId}/state</c>).</summary>
public sealed record GetMyContentState(ReaderContext Reader, string UserId, Guid ContentId) : IRequest<Result<ContentStateDto>>;
