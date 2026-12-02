using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record GetTerm(string Code, string Language) : IRequest<Result<TermDto>>;
