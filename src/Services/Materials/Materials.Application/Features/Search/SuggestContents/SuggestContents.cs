using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Search.SuggestContents;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SuggestContents(ExperienceCode? Experience, LanguageCode? Language, string? Q) : IRequest<Result<IReadOnlyList<Suggestion>>>;
