using Materials.Activity.Application.Courses;
using Materials.Activity.Application.Ports;
using Materials.Activity.Domain.Model;
using Materials.Activity.Infrastructure.Persistence;
using Materials.Shared.Domain;
using Materials.Shared.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Application.Completion;

/// <summary>
/// Zaliczenie quizu przez użytkownika (zdarzenie <c>QuizCompleted</c> serwisu testów, D17/D19). Konsument magistrali
/// powstaje w późniejszym zadaniu; dostarczanie jest „co najmniej raz”, więc obsługa jest idempotentna.
/// </summary>
public sealed record RecordQuizCompletion(string UserId, Guid QuizId, DateTimeOffset CompletedAt) : IRequest<Result<Done>>
{
    public const string RetryLater = "retry_later";
    public const string InvalidMessage = "invalid_message";
    public const int MaxUserIdLength = 64;
}

internal sealed class RecordQuizCompletionHandler(QuizCompletedHandler handler) : IRequestHandler<RecordQuizCompletion, Result<Done>>
{
    public async Task<Result<Done>> Handle(RecordQuizCompletion request, CancellationToken ct)
    {
        if (request.UserId is not { Length: > 0 and <= RecordQuizCompletion.MaxUserIdLength } || request.QuizId == Guid.Empty)
            return Failure.BadRequest(RecordQuizCompletion.InvalidMessage, "Zaliczenie quizu wymaga userId (do 64 znaków) i quizId.");

        try
        {
            await handler.HandleAsync(request.UserId, request.QuizId, request.CompletedAt, ct);
            return Done.Value;
        }
        catch (ActivityRetriesExhaustedException)
        {
            return Failure.Unavailable(RecordQuizCompletion.RetryLater, "Zapis koliduje z równoległym żądaniem. Ponów.");
        }
    }
}

/// <summary>
/// Zapisuje <see cref="UserQuizCompletion"/> (najwcześniejszy czas zostaje) i sprawdza ukończenie nieukończonych
/// materiałów użytkownika, których wersja z <see cref="UserContentState.LastVersionId"/> wymaga tego quizu.
/// </summary>
/// <remarks>
/// Zaliczenie jest zatwierdzane osobną, krótką transakcją przed sprawdzeniami, a każdy materiał jest sprawdzany we
/// własnej transakcji (zapisy na kursy, potem stan — ta sama kolejność blokad co zdarzenia klienta). Wyścig z postępem,
/// który spełnia próg: albo postęp widzi zatwierdzony quiz i kończy materiał, albo sprawdzenie po quizie czeka na
/// wiersz stanu zablokowany przez postęp i widzi jego zatwierdzony procent — w obu przypadkach warunkowa aktualizacja
/// stanu kończy materiał dokładnie raz. Przerwanie między transakcjami naprawia ponowne dostarczenie wiadomości.
/// </remarks>
internal sealed partial class QuizCompletedHandler(
    ActivityDbContext db, ICatalogFacts catalog, CompletionEvaluator completion, EnrollmentService enrollments,
    TimeProvider time, ILogger<QuizCompletedHandler> logger)
{
    private const int MaxAttempts = 5;

    public async Task HandleAsync(string userId, Guid quizId, DateTimeOffset completedAt, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var at = completedAt.ToUniversalTime() > now ? now : completedAt.ToUniversalTime();

        await InTransactionAsync(() => RecordAsync(userId, quizId, at, ct), ct);

        // READCOMMITTEDLOCK: stan zapisywany właśnie przez zdarzenie postępu (blokada X) ma być czekany i przeczytany po
        // zatwierdzeniu, a nie pominięty w starszej wersji — niezależnie od opcji READ_COMMITTED_SNAPSHOT bazy.
        var states = await db.UserContentStates
            .FromSql($"SELECT * FROM [activity].[ucsta_user_content_state] WITH (READCOMMITTEDLOCK) WHERE [ucsta_user_id] = {userId}")
            .AsNoTracking()
            .Where(s => s.Status != UserContentStatus.Completed)
            .Select(s => new { s.ContentId, s.LastVersionId })
            .ToListAsync(ct);
        if (states.Count == 0)
            return;

        var versions = await catalog.GetVersionsAsync([.. states.Select(s => s.LastVersionId)], ct);
        foreach (var state in states)
        {
            // Wersja niedostępna (np. materiał usunięty): pominięta.
            if (!versions.TryGetValue(state.LastVersionId, out var version) || version.ContentId != state.ContentId
                || !version.RequiredQuizIds.Contains(quizId))
                continue;

            await InTransactionAsync(async () =>
            {
                if (await enrollments.HasOpenAsync(userId, ct))
                    await enrollments.LockOpenAsync(userId, ct);
                await completion.EvaluateAsync(userId, version, at, ct);
            }, ct);
        }
    }

    /// <summary>Wstawia zaliczenie albo przesuwa jego czas na wcześniejszy; wyścig wstawień rozstrzyga indeks unikalny.</summary>
    private async Task RecordAsync(string userId, Guid quizId, DateTimeOffset at, CancellationToken ct)
    {
        var updated = await db.UserQuizCompletions
            .Where(q => q.UserId == userId && q.QuizId == quizId)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.CompletedAt, q => q.CompletedAt > at ? at : q.CompletedAt), ct);
        if (updated == 0)
        {
            db.UserQuizCompletions.Add(new UserQuizCompletion { Id = Guid.CreateVersion7(), UserId = userId, QuizId = quizId, CompletedAt = at });
        }
    }

    /// <summary>Transakcja z zapisem kontekstu; przegrana współbieżność (wyścig wstawień, zakleszczenie) — ponowienie.</summary>
    private async Task InTransactionAsync(Func<Task> work, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            try
            {
                await work();
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return;
            }
            catch (Exception exception) when (SqlErrors.IsConcurrencyLoss(exception))
            {
                if (attempt >= MaxAttempts)
                {
                    LogRetriesExhausted(logger, MaxAttempts);
                    throw new ActivityRetriesExhaustedException();
                }
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zaliczenie quizu przegrało współbieżność {Attempts} razy; do ponowienia.")]
    private static partial void LogRetriesExhausted(ILogger logger, int attempts);
}

/// <summary>Zapis przegrał współbieżność przy każdej próbie; bez wyjątku wewnętrznego (komunikat SQL zawiera wartości klucza).</summary>
public sealed class ActivityRetriesExhaustedException() : Exception("Zapis aktywności nie powiódł się z powodu współbieżności.");
