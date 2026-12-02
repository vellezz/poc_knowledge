namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class CourseVersionExperience
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string ExperienceCode { get; set; } = string.Empty;

    public CourseVersion CourseVersion { get; set; } = null!;
}
