using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents.ForgetOldClientEvents;

// The identifiers only guard against an event sent twice, and a phone does not send a batch again after months.
internal sealed class ForgetOldClientEventsHandler(IProcessedClientEventRepository processed, TimeProvider clock)
    : IRequestHandler<ForgetOldClientEventsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ForgetOldClientEventsCommand command, CancellationToken cancellationToken)
    {
        return await processed.DeleteReceivedBeforeAsync(clock.GetUtcNow() - command.KeepFor, command.AtMost, cancellationToken);
    }
}
