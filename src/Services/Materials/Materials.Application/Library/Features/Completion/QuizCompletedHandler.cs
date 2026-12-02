using Materials.Application.BuildingBlocks;
using Materials.Application.Library.Courses;
using Materials.Application.Library.Ports;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Library.Features.Completion;

/// <summary>
/// Zapisuje <see cref="QuizCompletion"/> (najwcześniejszy czas zostaje) i sprawdza ukończenie nieukończonych materiałów
/// użytkownika, których wersja najpóźniejszego zdarzenia wymaga tego quizu.
/// </summary>
/// <remarks>
/// Kroki (zaliczenie, potem każdy materiał: zapisy na kursy, potem stan — ta sama kolejność blokad co zdarzenia klienta)
/// działają w transakcji jednostki pracy. W Workerze to jedna transakcja: wszystkie kroki dołączają do transakcji inboxa
/// konsumenta i zatwierdzają się razem z nim. Przegrana współbieżność (wyścig wstawień, zakleszczenie z postępem) wycofuje
/// całość, a konsument ponawia wiadomość — tu nie ma własnych ponowień. Warunkowa aktualizacja stanu kończy materiał dokładnie
/// raz niezależnie od tego, kto wygra wyścig z postępem.
/// </remarks>
internal sealed class QuizCompletedHandler(
    IUnitOfWork unitOfWork, IQuizCompletionRepository quizzes, IContentProgressRepository progressStore, ICatalogFacts catalog,
    ContentCompletion completion, EnrollmentService enrollments, TimeProvider time)
{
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

    /// <summary>Krok w transakcji jednostki pracy (własnej albo dołączonej do transakcji konsumenta) z zapisem.</summary>
    private async Task InTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        await work();
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
