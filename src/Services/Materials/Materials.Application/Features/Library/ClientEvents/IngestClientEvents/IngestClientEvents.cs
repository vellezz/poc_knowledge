using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record IngestClientEvents(ExperienceCode? Experience, IReadOnlyList<ClientEvent>? Events) : IRequest<Result<IReadOnlyList<ClientEventResult>>>
{
    public const int MaxEvents = 200;
}
