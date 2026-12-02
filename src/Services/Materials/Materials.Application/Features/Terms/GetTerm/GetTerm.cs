using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Terms.GetTerm;

public sealed record GetTerm(string Code, string Language) : IRequest<Result<TermDto>>;
