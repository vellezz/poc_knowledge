namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class CourseRow : IListedParent
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }

    public List<CourseVersionRow> Versions { get; set; } = [];
}
