using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Contents.DeleteContent;

public sealed record DeleteContent(Guid ContentId) : ICommand;
