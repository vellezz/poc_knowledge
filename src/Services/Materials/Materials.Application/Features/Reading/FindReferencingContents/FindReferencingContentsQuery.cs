using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.FindReferencingContents;

public sealed record FindReferencingContentsQuery(
    ExperienceCode? Experience, LanguageCode? Language, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;
