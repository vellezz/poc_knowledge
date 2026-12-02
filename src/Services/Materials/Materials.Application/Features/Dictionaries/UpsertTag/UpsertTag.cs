using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Dictionaries;

public sealed record UpsertTag(string Code, string Language, TagInput Input) : IRequest<Result<Upserted<TagDto>>>;
