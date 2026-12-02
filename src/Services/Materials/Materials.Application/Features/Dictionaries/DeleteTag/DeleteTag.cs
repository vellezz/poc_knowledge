using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record DeleteTag(string Code, string Language) : IRequest<Result<Done>>;
