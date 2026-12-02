namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class CourseModule
{
    public Guid Id { get; set; }
    public Guid CourseVersionId { get; set; }
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;

    public CourseVersion CourseVersion { get; set; } = null!;
    public List<Lesson> Lessons { get; set; } = [];
}
