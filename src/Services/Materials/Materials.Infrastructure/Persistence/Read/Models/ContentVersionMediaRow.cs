namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentVersionMediaRow
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public Guid MediaId { get; set; }
}
