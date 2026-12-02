using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Tags.GetTag;

public sealed record GetTag(string Code, string Language) : IRequest<Result<TagDto>>;
