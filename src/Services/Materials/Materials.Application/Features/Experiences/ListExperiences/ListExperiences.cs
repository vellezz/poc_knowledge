using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Experiences.ListExperiences;

public sealed record ListExperiences : IRequest<Result<ItemList<ExperienceDto>>>;
