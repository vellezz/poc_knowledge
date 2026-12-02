namespace Materials.Infrastructure.Persistence.Read.Models;

public class CourseVersionExperienceRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string ExperienceCode { get; set; } = string.Empty;

    public CourseVersionRow CourseVersion { get; set; } = null!;
}
