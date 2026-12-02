namespace Materials.Infrastructure.Persistence.Read.Models;

public class CourseModuleRow
{
    public Guid Id { get; set; }
    public Guid CourseVersionId { get; set; }
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;

    public CourseVersionRow CourseVersion { get; set; } = null!;
    public List<LessonRow> Lessons { get; set; } = [];
}
