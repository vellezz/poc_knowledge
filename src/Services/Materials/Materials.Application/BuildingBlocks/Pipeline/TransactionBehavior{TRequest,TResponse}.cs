using Materials.Domain.BuildingBlocks;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Polly;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Granica transakcji komendy (ostatnie zachowanie potoku): otwiera transakcję (READ COMMITTED), wykonuje handler, a po
/// sukcesie zapisuje jednostkę pracy (zmiany agregatów razem z wierszami wynikającymi z ich zdarzeń domenowych — dziennik
/// obiegu i outbox) i zatwierdza. Porażka handlera niczego nie zapisuje.
/// <para>
/// Współbieżność jest optymistyczna: zapis przegrywa, gdy wiersz agregatu zmienił się od odczytu (<c>rowversion</c>) albo
/// gdy indeks unikalny rozstrzygnął wyścig na korzyść kogoś innego. Komenda <see cref="IRerunnableCommand"/> jest wtedy
/// wykonywana od nowa na świeżym stanie przez potok Polly <see cref="LostRaceRerun"/> (najwyżej
/// <see cref="LostRaceRerun.MaxAttempts"/> razy) — reguły agregatu rozstrzygają, czy nadal ma sens; pozostałe komendy i
/// wyczerpane próby kończą się 409 <c>concurrency_conflict</c>. Ofiara zakleszczenia nie jest tu łapana: host odpowiada
/// na nią „ponów później”.
/// </para>
/// <para>
/// W transakcji otwartej przez kogoś innego (konsument magistrali z inboxem) komenda tylko zapisuje: zatwierdza i wycofuje
/// właściciel, a przegrana współbieżność zostaje wyjątkiem — cała wiadomość jest ponawiana razem z jej wpisem inboxa.
/// </para>
/// </summary>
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
            // A rerun must load the aggregates afresh instead of reusing the tracked losers.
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
