using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record UpsertExperience(string Code, ExperienceInput Input) : IRequest<Result<Upserted<ExperienceDto>>>;
