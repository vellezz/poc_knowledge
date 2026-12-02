using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record GetTag(string Code, string Language) : IRequest<Result<TagDto>>;
