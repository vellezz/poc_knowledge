using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Quizzes;

public static class QuizCompletionErrors
{
    public static readonly Failure InvalidMessage = Failure.BadRequest(
        "invalid_message", "Zaliczenie quizu wymaga eventId, userId (do 64 znaków), quizId i completedAt.");
}
