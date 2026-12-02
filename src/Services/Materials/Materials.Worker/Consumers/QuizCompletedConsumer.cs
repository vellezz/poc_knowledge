using MassTransit;
using Materials.Application.Features.Library.Quizzes.RecordQuizCompletion;
using Materials.Contracts;
using MediatR;

namespace Materials.Worker.Consumers;

public sealed class QuizCompletedConsumer(ISender sender, ILogger<QuizCompletedConsumer> logger) : IConsumer<QuizCompleted>
{
    public async Task Consume(ConsumeContext<QuizCompleted> context)
    {
        var message = context.Message;
        var result = await sender.Send(new RecordQuizCompletionCommand(message.UserId, message.QuizId, message.CompletedAt, message.EventId), context.CancellationToken);
        if (result.Failure is { } failure) logger.LogWarning("QuizCompleted {EventId} rejected: {ErrorCode}", message.EventId, failure.Code);
    }
}
