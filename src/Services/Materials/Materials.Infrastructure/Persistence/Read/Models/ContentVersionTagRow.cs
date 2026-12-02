namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionTagRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string TagCode { get; set; } = string.Empty;

    public ContentVersionRow Version { get; set; } = null!;
}
