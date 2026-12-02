namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class Course : IListedParent
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }

    public List<CourseVersion> Versions { get; set; } = [];
}
