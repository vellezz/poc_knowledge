namespace Materials.Catalog.Entities;

public class ContentVersionMedia
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public Guid MediaId { get; set; }

    public ContentVersion Version { get; set; } = null!;
}
