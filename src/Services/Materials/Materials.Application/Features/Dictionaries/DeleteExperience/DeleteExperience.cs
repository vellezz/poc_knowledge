using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record DeleteExperience(string Code) : IRequest<Result<Done>>;
