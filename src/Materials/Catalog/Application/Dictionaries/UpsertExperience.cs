using Materials.Shared.Domain;
using Materials.Shared.Paging;
using MediatR;

namespace Materials.Catalog.Application.Dictionaries;

public sealed record UpsertExperience(string Code, ExperienceInput Input) : IRequest<Result<Upserted<ExperienceDto>>>;
