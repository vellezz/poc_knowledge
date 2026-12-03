using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Terms.UpsertTerm;

public sealed record UpsertTermCommand(string? Code, string? Language, TermInput Input) : ICommand<Result<Upserted<DictionariesTermDto>>>;
