using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContentState;

public sealed record GetMyContentStateQuery(string? Experience, string? Language, Guid ContentId) : IRequest<Result<ContentStateDto>>;
