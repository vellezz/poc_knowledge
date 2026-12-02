namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionSourceRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public int Order { get; set; }
    public string Text { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? Doi { get; set; }

    public ContentVersionRow Version { get; set; } = null!;
}
