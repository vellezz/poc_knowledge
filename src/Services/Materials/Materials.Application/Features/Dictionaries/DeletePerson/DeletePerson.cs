using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record DeletePerson(string Code, string Language) : IRequest<Result<Done>>;
