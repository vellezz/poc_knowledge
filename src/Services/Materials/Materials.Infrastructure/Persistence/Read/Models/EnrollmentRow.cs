namespace Materials.Infrastructure.Persistence.Read.Models;

/// <summary>Zapis użytkownika na kurs.</summary>
internal sealed class EnrollmentRow
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    public Guid CourseVersionId { get; set; }
    public Guid? LastLessonId { get; set; }
    public DateTimeOffset EnrolledAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
