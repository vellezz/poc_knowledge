using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.GetContentBatch;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetContentBatch(ExperienceCode? Experience, LanguageCode? Language, IReadOnlyList<Guid>? Ids, IReadOnlyList<string>? Slugs)
    : IRequest<Result<IReadOnlyList<ContentSummary>>>;
