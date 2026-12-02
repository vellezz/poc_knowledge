namespace Materials.Infrastructure.Persistence.Read.Models;

public class CourseVersionTagRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string TagCode { get; set; } = string.Empty;

    public CourseVersionRow CourseVersion { get; set; } = null!;
}
