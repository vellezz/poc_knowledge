using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Catalog.ReadModel;

public class Content : IListedParent
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public ContentType Type { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public List<ContentVersion> Versions { get; set; } = [];
}
