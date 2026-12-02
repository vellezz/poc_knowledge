using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Terms.GetTerm;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetTerm(string Code, string Language) : IRequest<Result<TermDto>>;
