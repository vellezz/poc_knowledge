using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Quizzes;

/// <summary>Porażki zaliczenia quizu.</summary>
public static class QuizCompletionErrors
{
    /// <summary>Wiadomość <c>QuizCompleted</c> bez wymaganych pól (konsument loguje ją i potwierdza).</summary>
    public static readonly Failure InvalidMessage = Failure.BadRequest(
        "invalid_message", "Zaliczenie quizu wymaga eventId, userId (do 64 znaków), quizId i completedAt.");
}
