using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Common;
using Materials.Application.Library.Courses;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Microsoft.Extensions.Logging;

namespace Materials.Application.Library.Features.Completion;

/// <summary>
/// Zapisuje <see cref="QuizCompletion"/> (najwcześniejszy czas zostaje) i sprawdza ukończenie nieukończonych materiałów
/// użytkownika, których wersja najpóźniejszego zdarzenia wymaga tego quizu.
/// </summary>
/// <remarks>
/// Zaliczenie jest zatwierdzane osobną, krótką transakcją przed sprawdzeniami, a każdy materiał jest sprawdzany we
/// własnej transakcji (zapisy na kursy, potem stan — ta sama kolejność blokad co zdarzenia klienta). Wyścig z postępem,
/// który spełnia próg: albo postęp widzi zatwierdzony quiz i kończy materiał, albo sprawdzenie po quizie czeka na
/// wiersz stanu zablokowany przez postęp i widzi jego zatwierdzony procent — w obu przypadkach warunkowa aktualizacja
/// stanu kończy materiał dokładnie raz. Przerwanie między transakcjami naprawia ponowne dostarczenie wiadomości.
/// </remarks>
internal sealed partial class QuizCompletedHandler(
    IActivityUnitOfWork unitOfWork, IQuizCompletionRepository quizzes, IContentProgressRepository progressStore, ICatalogFacts catalog,
    ContentCompletion completion, EnrollmentService enrollments, IPersistenceErrors errors, TimeProvider time,
    ILogger<QuizCompletedHandler> logger)
{
    private const int MaxAttempts = 5;

    public async Task HandleAsync(UserId userId, Guid quizId, DateTimeOffset completedAt, CancellationToken ct)
    {
        var at = ClientTime.Clamp(completedAt, time.GetUtcNow());

        await InTransactionAsync(() => quizzes.RecordAsync(QuizCompletion.Record(userId, quizId, at), ct), ct);

        // Odczyt blokujący: stan zapisywany właśnie przez zdarzenie postępu ma być czekany i przeczytany po zatwierdzeniu.
        var unfinished = await progressStore.UnfinishedAsync(userId, ct);
        if (unfinished.Count == 0)
            return;

        var versions = await catalog.GetVersionsAsync([.. unfinished.Select(s => s.LastVersionId)], ct);
        foreach (var state in unfinished)
        {
            // Wersja niedostępna (np. materiał usunięty): pominięta.
            if (!versions.TryGetValue(state.LastVersionId, out var version) || version.ContentId != state.ContentId
                || !version.RequiredQuizIds.Contains(quizId))
                continue;

            await InTransactionAsync(async () =>
            {
                if (await enrollments.HasOpenAsync(userId, ct))
                    await enrollments.LockOpenAsync(userId, ct);
                await completion.EvaluateAsync(ContentProgress.Of(userId, version.ContentId), version, at, ct);
            }, ct);
        }
    }

    /// <summary>Transakcja z zapisem jednostki pracy; przegrana współbieżność (wyścig wstawień, zakleszczenie) — ponowienie.</summary>
    private async Task InTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
            try
            {
                await work();
                await unitOfWork.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return;
            }
            catch (Exception exception) when (errors.IsConcurrencyLoss(exception))
            {
                if (attempt >= MaxAttempts)
                {
                    LogRetriesExhausted(logger, MaxAttempts);
                    throw new ActivityRetriesExhaustedException();
                }
            }
            finally
            {
                unitOfWork.DiscardChanges();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zaliczenie quizu przegrało współbieżność {Attempts} razy; do ponowienia.")]
    private static partial void LogRetriesExhausted(ILogger logger, int attempts);
}
