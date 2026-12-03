using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;
using MediatR;

namespace Materials.Application.Features.Library.ClientEvents;

// Runs inside the transaction: the marker is saved together with the changes of the handler, and a refused event leaves none.
internal sealed class ClientEventIdempotencyBehavior<TRequest, TResponse>(
    IProcessedClientEventRepository processed, ICurrentUser user, TimeProvider clock)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IClientEventCommand
    where TResponse : Result, IResultFactory<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var failure)) return TResponse.FromFailure(failure);
        if (await processed.ExistsAsync(userId, request.ClientEventId, cancellationToken)) return TResponse.FromFailure(ProcessedClientEventErrors.AlreadyApplied);
        var response = await next(cancellationToken);
        if (!response.IsSuccess) return response;
        processed.Add(ProcessedClientEvent.For(userId, request.ClientEventId, clock.GetUtcNow()));
        return response;
    }
}
