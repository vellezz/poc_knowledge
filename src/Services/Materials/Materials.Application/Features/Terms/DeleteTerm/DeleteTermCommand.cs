using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Terms.DeleteTerm;

public sealed record DeleteTermCommand(string? Code, string? Language) : ICommand;
