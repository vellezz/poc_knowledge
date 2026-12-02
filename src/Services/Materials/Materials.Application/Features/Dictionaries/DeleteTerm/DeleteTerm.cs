using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record DeleteTerm(string Code, string Language) : IRequest<Result<Done>>;
