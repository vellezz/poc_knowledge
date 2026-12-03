using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Tags.GetTag;

public sealed record GetTagQuery(string? Code, string? Language) : IRequest<Result<DictionariesTagDto>>;
