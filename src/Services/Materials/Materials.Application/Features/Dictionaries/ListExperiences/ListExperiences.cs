using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record ListExperiences : IRequest<Result<ItemList<ExperienceDto>>>;
