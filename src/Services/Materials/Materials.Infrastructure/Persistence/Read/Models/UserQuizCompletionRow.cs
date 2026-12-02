namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Zaliczony quiz użytkownika.</summary>
internal sealed class UserQuizCompletionRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid QuizId { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}
