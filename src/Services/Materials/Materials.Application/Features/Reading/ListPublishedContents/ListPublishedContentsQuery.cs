using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

public sealed record ListPublishedContentsQuery(string? Experience, string? Language, ContentListFilter Query)
    : IRequest<Result<Page<ContentSummary>>>;
