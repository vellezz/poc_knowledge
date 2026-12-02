namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class UserQuizCompletionRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid QuizId { get; set; }
    public DateTimeOffset CompletedAt { get; set; }
}
