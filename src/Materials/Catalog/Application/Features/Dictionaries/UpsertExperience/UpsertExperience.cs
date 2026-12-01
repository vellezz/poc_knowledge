using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Features.Dictionaries;

public sealed record UpsertExperience(string Code, ExperienceInput Input) : IRequest<Result<Upserted<ExperienceDto>>>;
