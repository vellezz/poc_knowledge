using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

public sealed record ListPublishedContentsQuery(ExperienceCode? Experience, LanguageCode? Language, ContentListQuery Query)
    : IRequest<Result<Page<ContentSummary>>>;
