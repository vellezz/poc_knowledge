namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class ContentVersionExperience
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string ExperienceCode { get; set; } = string.Empty;

    public ContentVersion Version { get; set; } = null!;
}
