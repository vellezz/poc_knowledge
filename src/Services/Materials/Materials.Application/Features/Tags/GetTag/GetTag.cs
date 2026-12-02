using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Tags.GetTag;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetTag(string Code, string Language) : IRequest<Result<TagDto>>;
