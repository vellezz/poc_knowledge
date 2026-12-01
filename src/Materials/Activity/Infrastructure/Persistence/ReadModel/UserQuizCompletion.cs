namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>Zaliczony quiz użytkownika (D10, D19: identyfikator quizu to GUID), zasilany zdarzeniem <c>QuizCompleted</c>.</summary>
public class UserQuizCompletion
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid QuizId { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}
