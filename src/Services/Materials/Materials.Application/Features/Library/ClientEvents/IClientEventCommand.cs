using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.Library.ClientEvents;

// An event the client may send again: the pipeline applies each ClientEventId of a user at most once.
public interface IClientEventCommand : ICommand
{
    Guid ClientEventId { get; }
}
