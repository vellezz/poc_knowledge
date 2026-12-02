using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.GetContent;

public sealed record GetContentQuery(Guid ContentId) : IRequest<Result<ContentsContentDetail>>;
