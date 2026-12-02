using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Time;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Quizzes;

namespace Materials.Application.Library.Features.Quizzes.RecordQuizCompletion;

/// <summary>
/// Zapisuje pierwsze zaliczenie (<see cref="QuizCompletion.Record"/>; po nim sprawdza się ukończenie materiałów, które wymagają
/// quizu) albo zostawia najwcześniejszy czas (<see cref="QuizCompletion.RecordAgain"/>). Czas wiadomości z przyszłości jest
/// przycinany do czasu serwera. W Workerze komenda działa w transakcji inboxa konsumenta: przegrana współbieżność jest
/// wyjątkiem i cała wiadomość jest ponawiana.
/// </summary>
internal sealed class RecordQuizCompletionHandler(IQuizCompletionRepository quizzes, IClock clock) : ICommandHandler<RecordQuizCompletion>
{
    public async Task<Result> Handle(RecordQuizCompletion command, CancellationToken cancellationToken)
    {
        if (!UserId.IsWellFormed(command.UserId)) return QuizCompletionErrors.InvalidMessage;
        if (command.QuizId == Guid.Empty || command.EventId == Guid.Empty) return QuizCompletionErrors.InvalidMessage;
        if (command.CompletedAt == default) return QuizCompletionErrors.InvalidMessage;
        var userId = UserId.From(command.UserId);
        var completedAt = ClientTime.Clamp(command.CompletedAt, clock.UtcNow);
        var completion = await quizzes.FindAsync(userId, command.QuizId, cancellationToken);
        if (completion is not null) return completion.RecordAgain(completedAt);
        quizzes.Add(QuizCompletion.Record(userId, command.QuizId, completedAt));
        return Result.Success();
    }
}
