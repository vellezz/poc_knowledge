namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class CourseModuleRow
{
    public Guid Id { get; set; }
    public Guid CourseVersionId { get; set; }
    public int Order { get; set; }
    public string Title { get; set; } = string.Empty;
}
