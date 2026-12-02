using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public sealed record IngestClientEvents(ExperienceCode? Experience, IReadOnlyList<ClientEvent>? Events) : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
}
