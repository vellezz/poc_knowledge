using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Read.Models;

internal sealed class ContentRow : IListedParent
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public ContentType Type { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public List<ContentVersionRow> Versions { get; set; } = [];
}
