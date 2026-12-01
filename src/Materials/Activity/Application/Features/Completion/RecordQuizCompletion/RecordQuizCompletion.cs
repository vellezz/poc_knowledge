using Materials.Activity.Domain.Common;
using Materials.Shared.Domain;
using MediatR;

namespace Materials.Activity.Application.Features.Completion;

/// <summary>
/// Zaliczenie quizu przez użytkownika (zdarzenie <c>QuizCompleted</c> serwisu testów, D17/D19). Przypadek użycia
/// wywoływany przez system: wysyła go wyłącznie konsument magistrali (<c>QuizCompletedConsumer</c>), użytkownik pochodzi
/// z wiadomości, nie z tokenu — żadne API HTTP go nie udostępnia (test architektury). Dostarczanie jest „co najmniej raz”,
/// więc obsługa jest idempotentna.
/// </summary>
public sealed record RecordQuizCompletion(string UserId, Guid QuizId, DateTimeOffset CompletedAt) : IRequest<Result<Done>>
{
    public const string RetryLater = "retry_later";
    public const string InvalidMessage = "invalid_message";
    public const int MaxUserIdLength = Domain.Common.UserId.MaxLength;
}
