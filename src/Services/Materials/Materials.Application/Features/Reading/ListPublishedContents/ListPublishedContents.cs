using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.ListPublishedContents;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record ListPublishedContents(ExperienceCode? Experience, LanguageCode? Language, ContentListQuery Query)
    : IRequest<Result<Page<ContentSummary>>>;
