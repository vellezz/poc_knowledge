using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Experiences.ListExperiences;

public sealed record ListExperiencesQuery : IRequest<Result<ItemList<ExperienceDto>>>;
