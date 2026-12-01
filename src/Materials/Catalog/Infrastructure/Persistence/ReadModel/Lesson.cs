namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class Lesson
{
    public Guid Id { get; set; }
    public Guid CourseModuleId { get; set; }
    public int Order { get; set; }
    public Guid ContentId { get; set; }

    public CourseModule CourseModule { get; set; } = null!;
    public Content Content { get; set; } = null!;
}
