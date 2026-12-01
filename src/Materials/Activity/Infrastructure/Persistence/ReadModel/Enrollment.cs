namespace Materials.Activity.Infrastructure.Persistence.ReadModel;

/// <summary>Zapis użytkownika na kurs.</summary>
public class Enrollment
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public Guid CourseId { get; set; }
    public Guid CourseVersionId { get; set; }
    public Guid? LastLessonId { get; set; }
    public DateTimeOffset EnrolledAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
