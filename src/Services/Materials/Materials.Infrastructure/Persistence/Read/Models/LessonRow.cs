namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class LessonRow
{
    public Guid Id { get; set; }
    public Guid CourseModuleId { get; set; }
    public int Order { get; set; }
    public Guid ContentId { get; set; }
}
