using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyHistory;

public sealed record GetMyHistoryQuery(string? Experience, string? Language, string? Status, string? Cursor, int? Limit) : IRequest<Result<Page<MyContentItem>>>;
