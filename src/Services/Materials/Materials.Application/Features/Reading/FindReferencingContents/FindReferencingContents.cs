using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Paging;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.FindReferencingContents;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record FindReferencingContents(
    ExperienceCode? Experience, LanguageCode? Language, string? Kind, string? Code, string? Role, string? Cursor, int? Limit)
    : IRequest<Result<Page<ContentSummary>>>;
