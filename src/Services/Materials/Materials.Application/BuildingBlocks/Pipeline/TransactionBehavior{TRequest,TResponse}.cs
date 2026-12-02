using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Granica transakcji komendy (ostatnie zachowanie potoku): otwiera transakcję (READ COMMITTED), wykonuje handler, a po
/// sukcesie zapisuje jednostkę pracy (zmiany agregatów razem z tym, co wynika z ich zdarzeń domenowych — dziennik obiegu,
/// outbox, reakcje innych agregatów) i zatwierdza. Porażka handlera niczego nie zapisuje.
/// <para>
/// Współbieżność jest optymistyczna: zapis przegrywa, gdy wiersz agregatu zmienił się od odczytu (<c>rowversion</c>) albo
/// gdy indeks unikalny rozstrzygnął wyścig na korzyść kogoś innego. Komenda <see cref="IRerunnableCommand"/> jest wtedy
/// wykonywana od nowa na świeżym stanie (najwyżej <see cref="MaxAttempts"/> razy) — reguły agregatu rozstrzygają, czy nadal
/// ma sens; pozostałe komendy i wyczerpane próby kończą się 409 <c>concurrency_conflict</c>. Ofiara zakleszczenia jest
/// wykonywana od nowa tylko w komendzie <see cref="IRerunnableCommand"/> i tylko do ostatniej próby; dalej trafia do hosta,
/// który odpowiada „ponów później”.
/// </para>
/// <para>
/// W transakcji otwartej przez kogoś innego (konsument magistrali z inboxem) komenda tylko zapisuje: zatwierdza i wycofuje
/// właściciel, a przegrana współbieżność zostaje wyjątkiem — cała wiadomość jest ponawiana razem z jej wpisem inboxa.
/// </para>
/// </summary>
internal sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork, IPersistenceErrors persistence)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
    where TResponse : Result, IResultFactory<TResponse>
{
    /// <summary>
    /// Próby komendy <see cref="IRerunnableCommand"/>. Zdarzenia klienta tego samego użytkownika i materiału (partie wysyłane
    /// równolegle z kolejki telefonu) zmieniają jeden wiersz: przegrany czeka chwilę (rosnący, losowy odstęp) i próbuje ponownie.
    /// </summary>
    public const int MaxAttempts = 10;

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        => unitOfWork.HasActiveTransaction
            ? HandleInJoinedTransactionAsync(next, cancellationToken)
            : HandleInOwnTransactionAsync(request is IRerunnableCommand ? MaxAttempts : 1, next, cancellationToken);

    private async Task<TResponse> HandleInOwnTransactionAsync(int attempts, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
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
            catch (Exception exception) when (persistence.IsStaleWrite(exception) || persistence.IsUniqueViolation(exception))
            {
                unitOfWork.DiscardChanges();
                if (attempt >= attempts)
                {
                    return TResponse.FromFailure(PersistenceConflicts.ConcurrencyConflict);
                }
            }
            catch (Exception exception) when (attempt < attempts && persistence.IsDeadlockVictim(exception))
            {
                unitOfWork.DiscardChanges();
            }

            await Task.Delay(BackOff(attempt), cancellationToken);
        }
    }

    /// <summary>Losowy odstęp przed ponownym wykonaniem, rosnący z próbą: równoległe przegrane nie trafiają znów na siebie.</summary>
    private static TimeSpan BackOff(int attempt) => TimeSpan.FromMilliseconds(Random.Shared.Next(1, 20 * attempt));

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
