using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.ListContents;

public sealed record ListContents(string? State, string? Language, string? Q, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentListItem>>>;
