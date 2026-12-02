using Materials.Application.Features.Reading;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

/// <summary>„Kontynuuj” (<c>GET /v1/me/continue</c>): rozpoczęte, nieukończone, od najnowszej aktywności; bez kursora.</summary>
public sealed record GetMyContinue(ReaderContext Reader, string UserId, int? Limit) : IRequest<Result<MyContentList>>;
