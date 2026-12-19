using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.CountContents;

public sealed record CountContentsQuery : IRequest<Result<ContentCounts>>;
