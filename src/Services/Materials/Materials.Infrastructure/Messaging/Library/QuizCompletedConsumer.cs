using MassTransit;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Library.Features.Completion;
using Materials.Contracts;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Infrastructure.Messaging.Library;

/// <summary>
/// Odbiór <see cref="QuizCompleted"/> z serwisu testów (D10, D17): jedna komenda <see cref="RecordQuizCompletion"/> bez
/// tokenu — przypadek użycia wywoływany przez system, użytkownik pochodzi z wiadomości. Idempotencję daje sama komenda
/// (najwcześniejsze zaliczenie zostaje, ukończenie materiału przechodzi raz). Porażka: wadliwa wiadomość — kolejka
/// <c>_error</c> bez ponowień; chwilowa niedostępność — ponowienia, potem <c>_error</c>.
/// </summary>
public sealed class QuizCompletedConsumer(ISender sender, ProcessingIdentity identity) : IConsumer<QuizCompleted>
{
    /// <summary>Kolejka konsumenta (stała; z nią wiąże się exchange <c>Materials.Contracts:QuizCompleted</c>).</summary>
    public const string QueueName = "materials-quiz-completed";

    public async Task Consume(ConsumeContext<QuizCompleted> context)
    {
        // Komenda z wiadomości działa w tożsamości systemowej, wybranej jawnie dla zakresu tego komunikatu.
        identity.UseSystemIdentity();
        var message = context.Message;
        var result = await sender.Send(new RecordQuizCompletion(message.UserId, message.QuizId, message.CompletedAt, message.EventId), context.CancellationToken);
        if (result.Failure is { } failure)
            throw new MessageRejectedException(nameof(QuizCompleted), failure.Code, retryable: failure.Kind == FailureKind.Unavailable);
    }
}
