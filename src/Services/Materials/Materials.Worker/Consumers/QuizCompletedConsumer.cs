using MassTransit;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Contracts;
using MediatR;

namespace Materials.Worker.Consumers;

/// <summary>
/// Odbiór <see cref="QuizCompleted"/> z serwisu testów (D10, D17): jedna komenda <see cref="RecordQuizCompletion"/> jako
/// system — użytkownik pochodzi z wiadomości. Ta sama wiadomość dostarczona ponownie jest pomijana przez inbox; inna wiadomość
/// o tym samym zaliczeniu nie zmienia nic, bo komenda jest idempotentna (najwcześniejsze zaliczenie zostaje, ukończenie
/// materiału przechodzi raz). Wadliwa wiadomość (porażka komendy) jest logowana i potwierdzana; błąd techniczny
/// (wyjątek) jest ponawiany, potem trafia do <c>materials-quiz-completed_error</c>.
/// </summary>
public sealed partial class QuizCompletedConsumer(ISender sender, ILogger<QuizCompletedConsumer> logger) : IConsumer<QuizCompleted>
{
    public async Task Consume(ConsumeContext<QuizCompleted> context)
    {
        var message = context.Message;
        var result = await sender.Send(new RecordQuizCompletion(message.UserId, message.QuizId, message.CompletedAt, message.EventId), context.CancellationToken);
        if (result.Failure is { } failure) LogRejected(logger, message.EventId, failure.Code);
    }

    [LoggerMessage(300, LogLevel.Warning, "QuizCompleted {EventId} rejected: {ErrorCode}")]
    private static partial void LogRejected(ILogger logger, Guid eventId, string errorCode);
}
