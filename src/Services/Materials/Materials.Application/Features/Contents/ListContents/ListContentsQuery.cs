using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.ListContents;

public sealed record ListContentsQuery(
    string? State, string? Language, string? Type, string? Experience, string? Tag, bool? Stale, bool? ReviewOverdue, bool? Todo, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentListItem>>>;
