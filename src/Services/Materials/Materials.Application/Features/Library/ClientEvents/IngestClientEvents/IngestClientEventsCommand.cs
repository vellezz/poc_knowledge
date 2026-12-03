using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public sealed record IngestClientEventsCommand(string? Experience, IReadOnlyList<ClientEvent>? Events) : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
}
