using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Experiences.ListExperiences;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record ListExperiences : IRequest<Result<ItemList<ExperienceDto>>>;
