namespace Materials.Infrastructure.Persistence.Read.Models;

public class ContentVersionExperienceRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string ExperienceCode { get; set; } = string.Empty;

    public ContentVersionRow Version { get; set; } = null!;
}
