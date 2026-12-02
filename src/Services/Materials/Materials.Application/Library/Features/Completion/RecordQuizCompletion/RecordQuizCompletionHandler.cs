using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Library.Features.Completion;

/// <summary>
/// Wadliwa wiadomość to porażka <c>invalid_message</c>. Wyczerpane ponowienia współbieżności
/// (<see cref="ActivityRetriesExhaustedException"/>) to błąd techniczny: wyjątek wraca do konsumenta, który ponawia wiadomość.
/// </summary>
internal sealed class RecordQuizCompletionHandler(QuizCompletedHandler handler) : IRequestHandler<RecordQuizCompletion, Result<Done>>
{
    public async Task<Result<Done>> Handle(RecordQuizCompletion request, CancellationToken ct)
    {
        if (!UserId.IsWellFormed(request.UserId) || request.QuizId == Guid.Empty || request.EventId == Guid.Empty || request.CompletedAt == default)
            return Failure.BadRequest(RecordQuizCompletion.InvalidMessage, "Zaliczenie quizu wymaga eventId, userId (do 64 znaków), quizId i completedAt.");

        await handler.HandleAsync(UserId.From(request.UserId), request.QuizId, request.CompletedAt, ct);
        return Done.Value;
    }
}
