using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Contents.RestoreContent;

/// <summary>Takes a deleted material out of the bin. What readers saw stays withdrawn until somebody publishes it again.</summary>
public sealed record RestoreContentCommand(Guid ContentId) : ICommand;
