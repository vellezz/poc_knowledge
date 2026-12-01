using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Infrastructure.Persistence.ReadModel;

public class ContentVersionPerson
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string PersonCode { get; set; } = string.Empty;
    public PersonRole Role { get; set; }
    public int Order { get; set; }

    public ContentVersion Version { get; set; } = null!;
}
