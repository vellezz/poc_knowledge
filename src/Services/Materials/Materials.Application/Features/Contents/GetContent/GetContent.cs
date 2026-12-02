using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.GetContent;

[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetContent(Guid ContentId) : IRequest<Result<ContentsContentDetail>>;
