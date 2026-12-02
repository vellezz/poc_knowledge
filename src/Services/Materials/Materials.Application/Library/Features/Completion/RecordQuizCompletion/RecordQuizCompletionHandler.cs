using Materials.Domain.Library.Common;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Library.Features.Completion;

internal sealed class RecordQuizCompletionHandler(QuizCompletedHandler handler) : IRequestHandler<RecordQuizCompletion, Result<Done>>
{
    public async Task<Result<Done>> Handle(RecordQuizCompletion request, CancellationToken ct)
    {
        if (!UserId.IsWellFormed(request.UserId) || request.QuizId == Guid.Empty || request.EventId == Guid.Empty || request.CompletedAt == default)
            return Failure.BadRequest(RecordQuizCompletion.InvalidMessage, "Zaliczenie quizu wymaga eventId, userId (do 64 znaków), quizId i completedAt.");

        try
        {
            await handler.HandleAsync(UserId.From(request.UserId), request.QuizId, request.CompletedAt, ct);
            return Done.Value;
        }
        catch (ActivityRetriesExhaustedException)
        {
            return Failure.Unavailable(RecordQuizCompletion.RetryLater, "Zapis koliduje z równoległym żądaniem. Ponów.");
        }
    }
}
