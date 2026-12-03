using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Tags.UpsertTag;

public sealed record UpsertTagCommand(string? Code, string? Language, TagInput Input) : ICommand<Result<Upserted<DictionariesTagDto>>>;
