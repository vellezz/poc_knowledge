using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Activity.Application.Features.Completion;

internal sealed class RecordQuizCompletionHandler(QuizCompletedHandler handler) : IRequestHandler<RecordQuizCompletion, Result<Done>>
{
    public async Task<Result<Done>> Handle(RecordQuizCompletion request, CancellationToken ct)
    {
        if (!UserId.IsWellFormed(request.UserId) || request.QuizId == Guid.Empty)
            return Failure.BadRequest(RecordQuizCompletion.InvalidMessage, "Zaliczenie quizu wymaga userId (do 64 znaków) i quizId.");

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
