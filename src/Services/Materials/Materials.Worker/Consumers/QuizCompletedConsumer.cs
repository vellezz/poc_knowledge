using MassTransit;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Contracts;
using MediatR;

namespace Materials.Worker.Consumers;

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
