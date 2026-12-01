using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.ContextMap.Features.MyLibrary;

/// <summary>„Kontynuuj” (<c>GET /v1/me/continue</c>): rozpoczęte, nieukończone, od najnowszej aktywności; bez kursora.</summary>
public sealed record GetMyContinue(ReaderContext Reader, string UserId, int? Limit) : IRequest<Result<MyContentList>>;
