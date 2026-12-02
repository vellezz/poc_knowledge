namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class ContentVersionTag
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string TagCode { get; set; } = string.Empty;

    public ContentVersion Version { get; set; } = null!;
}
