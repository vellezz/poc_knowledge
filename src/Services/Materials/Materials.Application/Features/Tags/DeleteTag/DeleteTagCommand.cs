using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Tags.DeleteTag;

public sealed record DeleteTagCommand(string? Code, string? Language) : ICommand;
