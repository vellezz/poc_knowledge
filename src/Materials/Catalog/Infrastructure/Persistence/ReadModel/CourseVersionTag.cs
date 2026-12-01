namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class CourseVersionTag
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string TagCode { get; set; } = string.Empty;

    public CourseVersion CourseVersion { get; set; } = null!;
}
