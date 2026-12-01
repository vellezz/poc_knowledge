using Materials.Activity.Application.Reading;
using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.ContextMap.Features.MyLibrary;

/// <summary>Stan materiału (<c>GET /v1/me/contents/{contentId}/state</c>).</summary>
public sealed record GetMyContentState(ReaderContext Reader, string UserId, Guid ContentId) : IRequest<Result<ContentStateDto>>;
