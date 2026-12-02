using Materials.Domain.BuildingBlocks;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Polly;

namespace Materials.Application.BuildingBlocks.Pipeline;

internal sealed class TransactionBehavior<TRequest, TResponse>(
    IUnitOfWork unitOfWork, IPersistenceErrors persistence, [FromKeyedServices(LostRaceRerun.PipelineKey)] ResiliencePipeline rerun)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
    where TResponse : Result, IResultFactory<TResponse>
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        => unitOfWork.HasActiveTransaction
            ? HandleInJoinedTransactionAsync(next, cancellationToken)
            : HandleInOwnTransactionAsync(request is IRerunnableCommand ? rerun : ResiliencePipeline.Empty, next, cancellationToken);

    private async Task<TResponse> HandleInOwnTransactionAsync(
        ResiliencePipeline pipeline, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            return await pipeline.ExecuteAsync(async token => await CommitOnceAsync(next, token), cancellationToken);
        }
        catch (Exception exception) when (LostRaceRerun.IsLostRace(persistence, exception))
        {
            return TResponse.FromFailure(PersistenceConflicts.ConcurrencyConflict);
        }
    }

    private async Task<TResponse> CommitOnceAsync(RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
            var response = await next(cancellationToken);
            if (!response.IsSuccess)
            {
                unitOfWork.DiscardChanges();
                return response;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch (Exception exception) when (LostRaceRerun.IsLostRace(persistence, exception))
        {
            unitOfWork.DiscardChanges();
            throw;
        }
    }

    private async Task<TResponse> HandleInJoinedTransactionAsync(RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var response = await next(cancellationToken);
        if (response.IsSuccess)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else
        {
            unitOfWork.DiscardChanges();
        }

        await transaction.CommitAsync(cancellationToken);
        return response;
    }
}
